using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PostFlow.Configuration;
using PostFlow.Services.Interfaces;

namespace PostFlow.Services;

public class ImageGenerationService : IImageGenerationService
{
    private readonly IGeminiClient _geminiClient;
    private readonly ICloudflareAiClient _cloudflareAiClient;
    private readonly CloudflareAISettings _cfSettings;
    private readonly IStorageService _storageService;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<ImageGenerationService> _logger;

    public ImageGenerationService(
        IGeminiClient geminiClient,
        ICloudflareAiClient cloudflareAiClient,
        IOptions<CloudflareAISettings> cfSettings,
        IStorageService storageService,
        IHttpClientFactory httpClientFactory,
        ILogger<ImageGenerationService> logger)
    {
        _geminiClient = geminiClient;
        _cloudflareAiClient = cloudflareAiClient;
        _cfSettings = cfSettings.Value;
        _storageService = storageService;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<string> GenerateImageUrlAsync(
        string userId,
        string prompt,
        string aspectRatio,
        string? style = null,
        string? referenceImageUrl = null,
        CancellationToken cancellationToken = default)
    {
        GeminiImageInput? referenceInput = null;
        if (!string.IsNullOrWhiteSpace(referenceImageUrl))
        {
            referenceInput = await LoadReferenceImageAsync(referenceImageUrl, cancellationToken);
        }

        var fullPrompt = BuildImagePrompt(prompt, style, referenceInput != null);
        var result = await _geminiClient.GenerateImageAsync(
            new GeminiImageRequest(fullPrompt, aspectRatio, referenceInput),
            cancellationToken);

        var extension = result.MimeType switch
        {
            "image/jpeg" => ".jpg",
            "image/webp" => ".webp",
            _ => ".png"
        };

        var folderName = $"posts/{userId}/{DateTime.UtcNow:yyyy}/{DateTime.UtcNow:MM}";
        var fileName = $"{Guid.NewGuid():N}{extension}";

        using var ms = new MemoryStream(result.ImageBytes);
        var objectKey = await _storageService.SaveFileAsync(ms, folderName, fileName, result.MimeType);
        var publicUrl = await _storageService.GeneratePresignedDownloadUrlAsync(objectKey, 24 * 365);

        _logger.LogInformation("Đã sinh ảnh qua {Model} và lưu R2: {Key}", result.Model, objectKey);
        return publicUrl;
    }

    public async Task<string> GenerateSceneImageAsync(
        string userId,
        string prompt,
        string aspectRatio,
        bool isEntity = false,
        string? styleAnchor = null,
        long? seed = null,
        CancellationToken cancellationToken = default)
    {
        var fullPrompt = BuildImagePrompt(prompt, styleAnchor, hasReference: false);

        if (_cloudflareAiClient.IsEnabled)
        {
            try
            {
                var imageBytes = await _cloudflareAiClient.GenerateImageAsync(fullPrompt, cancellationToken);

                var folderName = $"explainer/{userId}/{DateTime.UtcNow:yyyy}/{DateTime.UtcNow:MM}";
                var fileName = $"bg_{Guid.NewGuid():N}.jpg";
                using var ms = new MemoryStream(imageBytes);
                var objectKey = await _storageService.SaveFileAsync(ms, folderName, fileName, "image/jpeg");
                var publicUrl = await _storageService.GeneratePresignedDownloadUrlAsync(objectKey, 24 * 365);

                _logger.LogInformation("Đã sinh ảnh qua Cloudflare Workers AI và lưu R2: {Key}", objectKey);
                return publicUrl;
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                if (!_cfSettings.FallbackToGemini)
                {
                    _logger.LogWarning(ex, "Cloudflare Workers AI lỗi và FallbackToGemini=false.");
                    throw new InvalidOperationException($"Cloudflare Workers AI lỗi ({ex.Message}) và đã tắt fallback Gemini.", ex);
                }

                _logger.LogWarning(ex, "Cloudflare Workers AI lỗi, fallback sang Gemini.");
            }
        }

        if (!_cfSettings.FallbackToGemini)
        {
            throw new InvalidOperationException("Cloudflare Workers AI chưa bật/thiếu ApiToken và FallbackToGemini=false.");
        }

        return await GenerateImageUrlAsync(
            userId,
            fullPrompt,
            aspectRatio,
            style: null,
            referenceImageUrl: null,
            cancellationToken: cancellationToken);
    }

    private static string BuildImagePrompt(string prompt, string? style, bool hasReference)
    {
        var basePrompt = prompt.Trim();
        if (!string.IsNullOrWhiteSpace(style))
        {
            basePrompt += $", {style.Trim()} style";
        }
        if (hasReference)
        {
            basePrompt += ". Use the attached reference image as visual/style guidance while fulfilling the prompt.";
        }
        return basePrompt;
    }

    private async Task<GeminiImageInput?> LoadReferenceImageAsync(string url, CancellationToken cancellationToken)
    {
        try
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(20);
            using var response = await client.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Không thể tải ảnh mẫu từ {Url}: HTTP {Code}", url, (int)response.StatusCode);
                return null;
            }

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            var mimeType = response.Content.Headers.ContentType?.MediaType ?? "image/jpeg";
            return bytes.Length > 0 ? new GeminiImageInput(bytes, mimeType) : null;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Lỗi khi tải ảnh mẫu từ {Url}, tiếp tục sinh ảnh không có ảnh mẫu.", url);
            return null;
        }
    }
}
