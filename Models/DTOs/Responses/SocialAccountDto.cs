using System;
using PostFlow.Models;

namespace PostFlow.Models.DTOs.Responses
{
    public class SocialAccountDto
    {
        public string Id { get; set; } = string.Empty;
        public string UserId { get; set; } = string.Empty;
        public PlatformType Platform { get; set; }
        public string AccountName { get; set; } = string.Empty;
        public string ChannelIdOrPageId { get; set; } = string.Empty;
        public DateTime? TokenExpiresAt { get; set; }
        public bool IsActive { get; set; }

        /// <summary>true khi token bị nền tảng từ chối và người dùng cần kết nối lại kênh.</summary>
        public bool NeedsReconnect { get; set; }
        public bool IsTokenExpired { get; set; }
        public string? LastTokenError { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public static class SocialAccountMappingExtensions
    {
        public static SocialAccountDto ToDto(this SocialAccount account)
        {
            var utcExpiresAt = account.TokenExpiresAt.HasValue
                ? DateTime.SpecifyKind(account.TokenExpiresAt.Value, DateTimeKind.Utc)
                : (DateTime?)null;

            return new SocialAccountDto
            {
                Id = account.Id,
                UserId = account.UserId,
                Platform = account.Platform,
                AccountName = account.AccountName,
                ChannelIdOrPageId = account.ChannelIdOrPageId,
                TokenExpiresAt = utcExpiresAt,
                IsActive = account.IsActive,
                NeedsReconnect = account.NeedsReconnect,
                IsTokenExpired = utcExpiresAt.HasValue
                    && utcExpiresAt.Value <= DateTime.UtcNow
                    && string.IsNullOrEmpty(account.RefreshToken),
                LastTokenError = account.LastTokenError,
                CreatedAt = DateTime.SpecifyKind(account.CreatedAt, DateTimeKind.Utc)
            };
        }
    }
}
