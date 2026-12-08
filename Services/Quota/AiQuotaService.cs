using System;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;
using PostFlow.Data;
using PostFlow.Exceptions;
using PostFlow.Models;
using PostFlow.Services.Interfaces;

namespace PostFlow.Services.Quota
{
    /// <summary>
    /// Đếm và giới hạn số lượt gọi AI mỗi ngày của người dùng. Ngày được tính theo giờ Việt Nam (UTC+7),
    /// nên hạn mức làm mới vào 00:00 giờ Việt Nam.
    /// </summary>
    public class AiQuotaService : IAiQuotaService
    {
        public const string TrialLimitSettingKey = "AI_DAILY_LIMIT_TRIAL";
        public const string ProLimitSettingKey = "AI_DAILY_LIMIT_PRO";
        public const string ImageTrialLimitSettingKey = "IMAGE_DAILY_LIMIT_TRIAL";
        public const string ImageProLimitSettingKey = "IMAGE_DAILY_LIMIT_PRO";

        public const int Unlimited = -1;
        private const int DefaultTrialLimit = 100;
        private const int DefaultImageTrialLimit = 3;
        private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

        private readonly AppDbContext _context;
        private readonly INotificationService _notificationService;
        private readonly ILogger<AiQuotaService> _logger;

        public AiQuotaService(
            AppDbContext context,
            INotificationService notificationService,
            ILogger<AiQuotaService> logger)
        {
            _context = context;
            _notificationService = notificationService;
            _logger = logger;
        }

        /// <summary>Ngày hiện tại theo giờ Việt Nam.</summary>
        public static DateOnly TodayInVietnam() => DateOnly.FromDateTime(DateTime.UtcNow + VietnamOffset);

        /// <summary>Thời điểm UTC của 00:00 giờ Việt Nam ngày kế tiếp.</summary>
        public static DateTime NextResetUtc(DateOnly today) =>
            DateTime.SpecifyKind(today.AddDays(1).ToDateTime(TimeOnly.MinValue) - VietnamOffset, DateTimeKind.Utc);

        public async Task<AiQuotaStatus> GetStatusAsync(string userId)
        {
            var today = TodayInVietnam();
            var (plan, generalLimit, imageLimit) = await ResolvePlanAndLimitsAsync(userId);
            var (used, imageUsed, bonus) = await ReadUsageAsync(userId, today);
            return BuildStatus(plan, generalLimit, used, bonus, imageLimit, imageUsed, today);
        }

        public async Task<AiQuotaConsumeResult> TryConsumeAsync(string userId, AiQuotaType type = AiQuotaType.General)
        {
            var today = TodayInVietnam();
            var (plan, generalLimit, imageLimit) = await ResolvePlanAndLimitsAsync(userId);

            var targetLimit = type == AiQuotaType.Image ? imageLimit : generalLimit;
            // Không giới hạn: vẫn ghi nhận số lượt để admin theo dõi, nhưng không bao giờ chặn.
            var effectiveLimit = targetLimit == Unlimited ? int.MaxValue / 2 : targetLimit;

            var incremented = await TryIncrementAsync(userId, today, effectiveLimit, type);
            var (currentUsed, currentImageUsed, bonus) = await ReadUsageAsync(userId, today);
            var status = BuildStatus(plan, generalLimit, currentUsed, bonus, imageLimit, currentImageUsed, today);

            if (incremented == null) return new AiQuotaConsumeResult(false, status);

            if (type == AiQuotaType.General)
            {
                await NotifyThresholdsAsync(userId, status);
            }
            else
            {
                await NotifyImageExhaustedAsync(userId, status);
            }

            return new AiQuotaConsumeResult(true, status);
        }

        public async Task RefundAsync(string userId, AiQuotaType type = AiQuotaType.General)
        {
            var today = TodayInVietnam();
            try
            {
                if (type == AiQuotaType.Image)
                {
                    await _context.UserDailyAiUsages
                        .Where(u => u.UserId == userId && u.UsageDate == today && u.ImageCount > 0)
                        .ExecuteUpdateAsync(s => s
                            .SetProperty(u => u.ImageCount, u => u.ImageCount - 1)
                            .SetProperty(u => u.UpdatedAt, DateTime.UtcNow));
                }
                else
                {
                    await _context.UserDailyAiUsages
                        .Where(u => u.UserId == userId && u.UsageDate == today && u.RequestCount > 0)
                        .ExecuteUpdateAsync(s => s
                            .SetProperty(u => u.RequestCount, u => u.RequestCount - 1)
                            .SetProperty(u => u.UpdatedAt, DateTime.UtcNow));
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Không thể hoàn lượt AI ({Type}) cho user {UserId}", type, userId);
            }
        }

        /// <summary>
        /// Một câu SQL duy nhất: tạo dòng hoặc cộng 1 lượt chỉ khi chưa vượt hạn mức.
        /// Nhờ vậy nhiều request song song không thể cùng lọt qua ngưỡng.
        /// </summary>
        private async Task<int?> TryIncrementAsync(string userId, DateOnly today, int limit, AiQuotaType type)
        {
            const string generalSql = @"
                INSERT INTO ""UserDailyAiUsages"" (""UserId"", ""UsageDate"", ""RequestCount"", ""ImageCount"", ""BonusCount"", ""UpdatedAt"")
                SELECT @userId, @date, 1, 0, 0, @now
                WHERE @limit >= 1
                ON CONFLICT (""UserId"", ""UsageDate"") DO UPDATE
                SET ""RequestCount"" = ""UserDailyAiUsages"".""RequestCount"" + 1, ""UpdatedAt"" = @now
                WHERE ""UserDailyAiUsages"".""RequestCount"" < @limit + ""UserDailyAiUsages"".""BonusCount""
                RETURNING ""RequestCount"";";

            const string imageSql = @"
                INSERT INTO ""UserDailyAiUsages"" (""UserId"", ""UsageDate"", ""RequestCount"", ""ImageCount"", ""BonusCount"", ""UpdatedAt"")
                SELECT @userId, @date, 0, 1, 0, @now
                WHERE @limit >= 1
                ON CONFLICT (""UserId"", ""UsageDate"") DO UPDATE
                SET ""ImageCount"" = ""UserDailyAiUsages"".""ImageCount"" + 1, ""UpdatedAt"" = @now
                WHERE ""UserDailyAiUsages"".""ImageCount"" < @limit
                RETURNING ""ImageCount"";";

            var connection = _context.Database.GetDbConnection();
            var openedHere = connection.State != ConnectionState.Open;
            if (openedHere) await connection.OpenAsync();
            try
            {
                await using var command = connection.CreateCommand();
                command.CommandText = type == AiQuotaType.Image ? imageSql : generalSql;
                var currentTransaction = _context.Database.CurrentTransaction;
                if (currentTransaction != null) command.Transaction = currentTransaction.GetDbTransaction();

                command.Parameters.Add(new NpgsqlParameter("userId", NpgsqlDbType.Text) { Value = userId });
                command.Parameters.Add(new NpgsqlParameter("date", NpgsqlDbType.Date) { Value = today });
                command.Parameters.Add(new NpgsqlParameter("now", NpgsqlDbType.Timestamp) { Value = DateTime.UtcNow });
                command.Parameters.Add(new NpgsqlParameter("limit", NpgsqlDbType.Integer) { Value = limit });

                var scalar = await command.ExecuteScalarAsync();
                return scalar is int count ? count : null;
            }
            finally
            {
                if (openedHere) await connection.CloseAsync();
            }
        }

        private async Task<(int Used, int ImageUsed, int Bonus)> ReadUsageAsync(string userId, DateOnly today)
        {
            var usage = await _context.UserDailyAiUsages
                .AsNoTracking()
                .Where(u => u.UserId == userId && u.UsageDate == today)
                .Select(u => new { u.RequestCount, u.ImageCount, u.BonusCount })
                .FirstOrDefaultAsync();
            return (usage?.RequestCount ?? 0, usage?.ImageCount ?? 0, usage?.BonusCount ?? 0);
        }

        /// <summary>Hạn mức gốc trong ngày: Admin không giới hạn → override riêng của user → cấu hình theo gói.</summary>
        private async Task<(string Plan, int GeneralLimit, int ImageLimit)> ResolvePlanAndLimitsAsync(string userId)
        {
            var user = await _context.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.Role, u.Plan, u.DailyAiLimitOverride })
                .FirstOrDefaultAsync()
                ?? throw new NotFoundException("Không tìm thấy thông tin người dùng.");

            if (string.Equals(user.Role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                return (user.Plan, Unlimited, Unlimited);
            }

            var isPro = string.Equals(user.Plan, UserPlans.Pro, StringComparison.OrdinalIgnoreCase);
            var generalKey = isPro ? ProLimitSettingKey : TrialLimitSettingKey;
            var imageKey = isPro ? ImageProLimitSettingKey : ImageTrialLimitSettingKey;

            var settings = await _context.SystemSettings.AsNoTracking()
                .Where(s => s.Key == generalKey || s.Key == imageKey)
                .ToDictionaryAsync(s => s.Key, s => s.Value);

            int generalLimit;
            if (user.DailyAiLimitOverride.HasValue)
            {
                generalLimit = NormalizeLimit(user.DailyAiLimitOverride.Value);
            }
            else if (settings.TryGetValue(generalKey, out var rawGen) && int.TryParse(rawGen, out var parsedGen))
            {
                generalLimit = NormalizeLimit(parsedGen);
            }
            else
            {
                generalLimit = isPro ? Unlimited : DefaultTrialLimit;
            }

            int imageLimit;
            if (settings.TryGetValue(imageKey, out var rawImg) && int.TryParse(rawImg, out var parsedImg))
            {
                imageLimit = NormalizeLimit(parsedImg);
            }
            else
            {
                imageLimit = isPro ? Unlimited : DefaultImageTrialLimit;
            }

            return (user.Plan, generalLimit, imageLimit);
        }

        private static int NormalizeLimit(int value) => value < 0 ? Unlimited : value;

        private static AiQuotaStatus BuildStatus(
            string plan, int limit, int used, int bonus, int imageLimit, int imageUsed, DateOnly today)
        {
            var unlimited = limit == Unlimited;
            var remaining = unlimited ? Unlimited : Math.Max(0, limit + bonus - used);

            var imageUnlimited = imageLimit == Unlimited;
            var imageRemaining = imageUnlimited ? Unlimited : Math.Max(0, imageLimit - imageUsed);

            return new AiQuotaStatus(
                plan,
                limit,
                bonus,
                used,
                remaining,
                unlimited,
                NextResetUtc(today),
                imageLimit,
                imageUsed,
                imageRemaining,
                imageUnlimited);
        }

        /// <summary>Gửi thông báo cho user khi chạm 80% và khi dùng hết hạn mức.</summary>
        private async Task NotifyThresholdsAsync(string userId, AiQuotaStatus status)
        {
            if (status.IsUnlimited) return;

            var total = status.Limit + status.Bonus;
            if (total <= 0) return;

            var warnAt = (int)Math.Ceiling(total * 0.8);
            try
            {
                if (status.Used == total)
                {
                    await _notificationService.CreateNotificationAsync(
                        userId,
                        "Đã hết lượt dùng AI hôm nay",
                        $"Bạn đã dùng hết {total} lượt AI trong ngày. Hạn mức sẽ được làm mới lúc 00:00.",
                        NotificationType.Warning,
                        "/settings?tab=account",
                        new { type = "AI_QUOTA_EXHAUSTED", limit = total });
                }
                else if (status.Used == warnAt && warnAt < total)
                {
                    await _notificationService.CreateNotificationAsync(
                        userId,
                        "Sắp hết lượt dùng AI hôm nay",
                        $"Bạn đã dùng {status.Used}/{total} lượt AI trong ngày.",
                        NotificationType.Info,
                        "/settings?tab=account",
                        new { type = "AI_QUOTA_NEAR_LIMIT", used = status.Used, limit = total });
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Không thể gửi thông báo hạn mức AI cho user {UserId}", userId);
            }
        }

        private async Task NotifyImageExhaustedAsync(string userId, AiQuotaStatus status)
        {
            if (status.IsImageUnlimited || status.ImageLimit <= 0 || status.ImageUsed != status.ImageLimit) return;

            try
            {
                await _notificationService.CreateNotificationAsync(
                    userId,
                    "Đã hết lượt tạo ảnh AI hôm nay",
                    $"Bạn đã dùng hết {status.ImageLimit} lượt tạo ảnh AI trong ngày. Hạn mức sẽ được làm mới lúc 00:00.",
                    NotificationType.Warning,
                    "/settings?tab=account",
                    new { type = "IMAGE_QUOTA_EXHAUSTED", limit = status.ImageLimit });
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Không thể gửi thông báo hạn mức ảnh cho user {UserId}", userId);
            }
        }
    }
}
