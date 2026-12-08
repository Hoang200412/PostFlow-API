using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PostFlow.Configuration;
using PostFlow.Data;
using PostFlow.Exceptions;
using PostFlow.Models;
using PostFlow.Models.DTOs.Requests;
using PostFlow.Models.DTOs.Responses;
using PostFlow.Services.Interfaces;

namespace PostFlow.Services
{
    public class ChannelService : IChannelService
    {
        private readonly AppDbContext _context;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly PlatformSettings _platformSettings;
        private readonly ILogger<ChannelService> _logger;

        public ChannelService(
            AppDbContext context,
            IHttpClientFactory httpClientFactory,
            IOptions<PlatformSettings> platformSettings,
            ILogger<ChannelService> logger)
        {
            _context = context;
            _httpClientFactory = httpClientFactory;
            _platformSettings = platformSettings.Value;
            _logger = logger;
        }

        public async Task<IEnumerable<SocialAccountDto>> GetListAsync(string userId)
        {
            var list = await _context.SocialAccounts
                .Where(sa => sa.UserId == userId)
                .OrderBy(sa => sa.Platform)
                .ToListAsync();

            return list.Select(sa => sa.ToDto());
        }

        public async Task<SocialAccountDto> ConnectAsync(string userId, ConnectChannelRequest request)
        {
            throw new BadRequestException("Kết nối kênh phải được thực hiện qua OAuth để nhận thông tin xác thực hợp lệ.");
        }

        public async Task<SocialAccountDto> SyncAsync(string userId, string id, CancellationToken cancellationToken = default)
        {
            var channel = await _context.SocialAccounts
                .FirstOrDefaultAsync(sa => sa.Id == id && sa.UserId == userId, cancellationToken)
                ?? throw new NotFoundException($"Không tìm thấy kênh social với ID {id}");

            if (string.IsNullOrWhiteSpace(channel.AccessToken))
            {
                SocialAccountTokenHealth.MarkNeedsReconnect(channel, "Kênh chưa có Access Token hợp lệ.");
                await _context.SaveChangesAsync(cancellationToken);
                return channel.ToDto();
            }

            switch (channel.Platform)
            {
                case PlatformType.FacebookReels:
                    await SyncFacebookAsync(channel, cancellationToken);
                    break;
                case PlatformType.YouTube:
                    await SyncYouTubeAsync(channel, cancellationToken);
                    break;
                case PlatformType.TikTok:
                    await SyncTikTokAsync(channel, cancellationToken);
                    break;
            }

            await _context.SaveChangesAsync(cancellationToken);
            return channel.ToDto();
        }

        public async Task DisconnectAsync(string userId, string id)
        {
            var channel = await _context.SocialAccounts
                .FirstOrDefaultAsync(sa => sa.Id == id && sa.UserId == userId);

            if (channel == null)
            {
                throw new NotFoundException($"Không tìm thấy kênh social với ID {id}");
            }

            var hasActiveJobs = await _context.UploadJobs
                .AnyAsync(j => j.SocialAccountId == id && (j.Status == UploadStatus.Pending || j.Status == UploadStatus.Processing));

            if (hasActiveJobs)
            {
                throw new ConflictException("Không thể hủy kết nối kênh khi có bài đăng đang chờ hoặc đang tải lên.");
            }

            _context.SocialAccounts.Remove(channel);
            await _context.SaveChangesAsync();
        }

        private async Task SyncFacebookAsync(SocialAccount channel, CancellationToken cancellationToken)
        {
            var client = _httpClientFactory.CreateClient();
            var url = $"https://graph.facebook.com/v19.0/{channel.ChannelIdOrPageId}?fields=id,name&access_token={Uri.EscapeDataString(channel.AccessToken)}";

            using var response = await client.GetAsync(url, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("name", out var nameEl) && !string.IsNullOrWhiteSpace(nameEl.GetString()))
                {
                    channel.AccountName = nameEl.GetString()!;
                }
                channel.IsActive = true;
                SocialAccountTokenHealth.Clear(channel);
                return;
            }

            if (response.StatusCode == HttpStatusCode.Unauthorized
                || response.StatusCode == HttpStatusCode.BadRequest
                || SocialAccountTokenHealth.IsAuthError(body)
                || body.Contains("OAuthException", StringComparison.OrdinalIgnoreCase))
            {
                SocialAccountTokenHealth.MarkNeedsReconnect(channel, ExtractMetaError(body));
                return;
            }

            _logger.LogWarning("Đồng bộ Facebook Page {Id} gặp lỗi tạm thời HTTP {Code}", channel.Id, (int)response.StatusCode);
        }

        private async Task SyncYouTubeAsync(SocialAccount channel, CancellationToken cancellationToken)
        {
            var client = _httpClientFactory.CreateClient();
            using var req = new HttpRequestMessage(HttpMethod.Get, "https://www.googleapis.com/youtube/v3/channels?part=snippet&mine=true");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", channel.AccessToken);

            using var response = await client.SendAsync(req, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                channel.IsActive = true;
                SocialAccountTokenHealth.Clear(channel);
                return;
            }

            if (response.StatusCode == HttpStatusCode.Unauthorized && !string.IsNullOrWhiteSpace(channel.RefreshToken))
            {
                var refreshed = await TryRefreshGoogleTokenAsync(client, channel, cancellationToken);
                if (refreshed)
                {
                    channel.IsActive = true;
                    SocialAccountTokenHealth.Clear(channel);
                    return;
                }
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (response.StatusCode == HttpStatusCode.Unauthorized || SocialAccountTokenHealth.IsAuthError(body))
            {
                SocialAccountTokenHealth.MarkNeedsReconnect(channel, "Token YouTube đã hết hạn hoặc bị thu hồi.");
            }
        }

        private async Task<bool> TryRefreshGoogleTokenAsync(HttpClient client, SocialAccount channel, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(_platformSettings.YouTube.ClientId)
                || string.IsNullOrWhiteSpace(_platformSettings.YouTube.ClientSecret))
            {
                return false;
            }

            var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = _platformSettings.YouTube.ClientId,
                ["client_secret"] = _platformSettings.YouTube.ClientSecret,
                ["refresh_token"] = channel.RefreshToken,
                ["grant_type"] = "refresh_token"
            });

            using var resp = await client.PostAsync("https://oauth2.googleapis.com/token", form, cancellationToken);
            var body = await resp.Content.ReadAsStringAsync(cancellationToken);
            if (!resp.IsSuccessStatusCode)
            {
                SocialAccountTokenHealth.MarkNeedsReconnect(channel, $"YouTube refresh token thất bại: {body}");
                return false;
            }

            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("access_token", out var tokenEl) && !string.IsNullOrWhiteSpace(tokenEl.GetString()))
            {
                channel.AccessToken = tokenEl.GetString()!;
                if (doc.RootElement.TryGetProperty("expires_in", out var expEl))
                {
                    channel.TokenExpiresAt = DateTime.UtcNow.AddSeconds(expEl.GetInt32());
                }
                return true;
            }
            return false;
        }

        private async Task SyncTikTokAsync(SocialAccount channel, CancellationToken cancellationToken)
        {
            var client = _httpClientFactory.CreateClient();
            if (channel.TokenExpiresAt.HasValue && channel.TokenExpiresAt.Value <= DateTime.UtcNow && !string.IsNullOrWhiteSpace(channel.RefreshToken))
            {
                await TryRefreshTikTokTokenAsync(client, channel, cancellationToken);
            }

            using var req = new HttpRequestMessage(HttpMethod.Get, "https://open.tiktokapis.com/v2/user/info/?fields=open_id,display_name");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", channel.AccessToken);

            using var response = await client.SendAsync(req, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                channel.IsActive = true;
                SocialAccountTokenHealth.Clear(channel);
                return;
            }

            if (response.StatusCode == HttpStatusCode.Unauthorized || SocialAccountTokenHealth.IsAuthError(body))
            {
                SocialAccountTokenHealth.MarkNeedsReconnect(channel, "Token TikTok đã hết hạn hoặc bị thu hồi.");
            }
        }

        private async Task TryRefreshTikTokTokenAsync(HttpClient client, SocialAccount channel, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(_platformSettings.TikTok.ClientKey)
                || string.IsNullOrWhiteSpace(_platformSettings.TikTok.ClientSecret))
            {
                return;
            }

            var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_key"] = _platformSettings.TikTok.ClientKey,
                ["client_secret"] = _platformSettings.TikTok.ClientSecret,
                ["grant_type"] = "refresh_token",
                ["refresh_token"] = channel.RefreshToken
            });

            using var resp = await client.PostAsync("https://open.tiktokapis.com/v2/oauth/token/", form, cancellationToken);
            var body = await resp.Content.ReadAsStringAsync(cancellationToken);
            if (!resp.IsSuccessStatusCode)
            {
                SocialAccountTokenHealth.MarkNeedsReconnect(channel, $"TikTok refresh token thất bại: {body}");
                return;
            }

            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("access_token", out var tokenEl) && !string.IsNullOrWhiteSpace(tokenEl.GetString()))
            {
                channel.AccessToken = tokenEl.GetString()!;
                if (doc.RootElement.TryGetProperty("refresh_token", out var refEl) && !string.IsNullOrWhiteSpace(refEl.GetString()))
                {
                    channel.RefreshToken = refEl.GetString()!;
                }
                if (doc.RootElement.TryGetProperty("expires_in", out var expEl))
                {
                    channel.TokenExpiresAt = DateTime.UtcNow.AddSeconds(expEl.GetInt32());
                }
            }
        }

        private static string ExtractMetaError(string body)
        {
            try
            {
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("error", out var err)
                    && err.TryGetProperty("message", out var msg))
                {
                    return msg.GetString() ?? body;
                }
            }
            catch { }
            return body;
        }
    }
}
