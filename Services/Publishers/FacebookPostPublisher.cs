using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using PostFlow.Models;
using PostFlow.Services.Interfaces;

namespace PostFlow.Services.Publishers;

public class FacebookPostPublisher : IPostPublisher
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<FacebookPostPublisher> _logger;

    public FacebookPostPublisher(
        IHttpClientFactory httpClientFactory,
        ILogger<FacebookPostPublisher> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public PlatformType Platform => PlatformType.FacebookReels;

    public async Task<PostPublishOutcome> PublishAsync(
        Post post,
        string caption,
        SocialAccount account,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(account.ChannelIdOrPageId) || string.IsNullOrWhiteSpace(account.AccessToken))
        {
            return new PostPublishOutcome(false, ErrorMessage: "Tài khoản Facebook chưa có Page ID hoặc Page Access Token.");
        }

        if (string.IsNullOrWhiteSpace(post.ImageUrl))
        {
            return new PostPublishOutcome(false, ErrorMessage: "Bài viết chưa có hình ảnh để đăng lên Facebook.");
        }

        try
        {
            var client = _httpClientFactory.CreateClient();
            var url = $"https://graph.facebook.com/v19.0/{account.ChannelIdOrPageId}/photos";
            var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["url"] = post.ImageUrl,
                ["caption"] = caption,
                ["published"] = "true",
                ["access_token"] = account.AccessToken
            });

            using var response = await client.PostAsync(url, form, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var errorMessage = ParseMetaError(body);
                _logger.LogWarning("Đăng ảnh Facebook thất bại cho Post {PostId}: {Error}", post.Id, errorMessage);
                return new PostPublishOutcome(false, ErrorMessage: errorMessage);
            }

            using var doc = JsonDocument.Parse(body);
            var postId = doc.RootElement.TryGetProperty("post_id", out var pidEl)
                ? pidEl.GetString()
                : doc.RootElement.TryGetProperty("id", out var idEl)
                    ? idEl.GetString()
                    : null;

            var postUrl = !string.IsNullOrWhiteSpace(postId)
                ? $"https://www.facebook.com/{postId}"
                : null;

            return new PostPublishOutcome(true, postId, postUrl);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(ex, "Lỗi ngoại lệ khi đăng bài {PostId} lên Facebook", post.Id);
            return new PostPublishOutcome(false, ErrorMessage: ex.Message);
        }
    }

    private static string ParseMetaError(string body)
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
