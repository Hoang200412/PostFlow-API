using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PostFlow.Configuration;
using PostFlow.Services.Interfaces;

namespace PostFlow.Services;

public class CloudflareAiClient : ICloudflareAiClient
{
    private readonly HttpClient _httpClient;
    private readonly CloudflareAISettings _settings;
    private readonly ILogger<CloudflareAiClient> _logger;

    public CloudflareAiClient(
        HttpClient httpClient,
        IOptions<CloudflareAISettings> settings,
        ILogger<CloudflareAiClient> logger)
    {
        _httpClient = httpClient;
        _settings = settings.Value;
        _logger = logger;
    }

    public bool IsEnabled =>
        _settings.Enabled
        && !string.IsNullOrWhiteSpace(_settings.AccountId)
        && !string.IsNullOrWhiteSpace(_settings.ApiToken);

    public async Task<byte[]> GenerateImageAsync(
        string prompt,
        CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
        {
            throw new InvalidOperationException("Cloudflare Workers AI chưa được bật hoặc thiếu AccountId/ApiToken.");
        }

        var model = string.IsNullOrWhiteSpace(_settings.Model)
            ? "@cf/black-forest-labs/flux-1-schnell"
            : _settings.Model.Trim();
        var steps = Math.Clamp(_settings.Steps, 1, 8);
        var url = $"https://api.cloudflare.com/client/v4/accounts/{_settings.AccountId.Trim()}/ai/run/{model}";

        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _settings.ApiToken.Trim());
        request.Content = new StringContent(
            JsonSerializer.Serialize(new { prompt, steps }),
            Encoding.UTF8,
            "application/json");

        var sw = System.Diagnostics.Stopwatch.StartNew();
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        sw.Stop();

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Cloudflare Workers AI lỗi HTTP {(int)response.StatusCode}: {body}");
        }

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        if (!root.TryGetProperty("success", out var successProp) || !successProp.GetBoolean())
        {
            throw new InvalidOperationException($"Cloudflare Workers AI trả về thất bại: {body}");
        }

        if (!root.TryGetProperty("result", out var resultProp) ||
            !resultProp.TryGetProperty("image", out var imageProp))
        {
            throw new InvalidOperationException("Cloudflare Workers AI không trả về dữ liệu result.image.");
        }

        var base64 = imageProp.GetString();
        if (string.IsNullOrWhiteSpace(base64))
        {
            throw new InvalidOperationException("Cloudflare Workers AI trả về chuỗi ảnh rỗng.");
        }

        var bytes = Convert.FromBase64String(base64);
        _logger.LogInformation("Cloudflare Workers AI ({Model}) sinh ảnh xong trong {Ms}ms ({Bytes} bytes).",
            model, sw.ElapsedMilliseconds, bytes.Length);
        return bytes;
    }
}
