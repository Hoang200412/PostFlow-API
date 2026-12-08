using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using PostFlow.Models;
using PostFlow.Services.Interfaces;

namespace PostFlow.Services.Publishers;

public class TikTokPostPublisher : IPostPublisher
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<TikTokPostPublisher> _logger;

    public TikTokPostPublisher(
        IHttpClientFactory httpClientFactory,
        ILogger<TikTokPostPublisher> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public PlatformType Platform => PlatformType.TikTok;

    public async Task<PostPublishOutcome> PublishAsync(
        Post post,
        string caption,
        SocialAccount account,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(account.AccessToken))
        {
            return new PostPublishOutcome(false, ErrorMessage: "Tài khoản TikTok chưa có Access Token hợp lệ.");
        }

        if (string.IsNullOrWhiteSpace(post.ImageUrl))
        {
            return new PostPublishOutcome(false, ErrorMessage: "Bài viết chưa có hình ảnh để đăng lên TikTok.");
        }

        try
        {
            var client = _httpClientFactory.CreateClient();
            var payload = new
            {
                post_info = new
                {
                    title = string.IsNullOrWhiteSpace(post.Title) ? "Bài viết mới" : post.Title,
                    description = caption,
                    privacy_level = "PUBLIC_TO_EVERYONE",
                    disable_comment = false,
                    auto_add_music = true
                },
                source_info = new
                {
                    source = "PULL_FROM_URL",
                    photo_cover_index = 0,
                    photo_images = new[] { post.ImageUrl }
                },
                post_mode = "DIRECT_POST",
                media_type = "PHOTO"
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, "https://open.tiktokapis.com/v2/post/publish/content/init/");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", account.AccessToken);
            request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

            using var response = await client.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Đăng ảnh TikTok thất bại cho Post {PostId}: {Body}", post.Id, body);
                return new PostPublishOutcome(false, ErrorMessage: $"TikTok API lỗi ({(int)response.StatusCode}): {body}");
            }

            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error", out var err)
                && err.TryGetProperty("code", out var codeEl)
                && codeEl.GetString() != "ok")
            {
                var msg = err.TryGetProperty("message", out var msgEl) ? msgEl.GetString() : body;
                return new PostPublishOutcome(false, ErrorMessage: $"TikTok từ chối đăng bài: {msg}");
            }

            string? publishId = null;
            if (doc.RootElement.TryGetProperty("data", out var dataEl)
                && dataEl.TryGetProperty("publish_id", out var pidEl))
            {
                publishId = pidEl.GetString();
            }

            return new PostPublishOutcome(true, publishId);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(ex, "Lỗi ngoại lệ khi đăng bài {PostId} lên TikTok", post.Id);
            return new PostPublishOutcome(false, ErrorMessage: ex.Message);
        }
    }
}
