
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using PostFlow.Services.Explainer;
using PostFlow.Services.Interfaces;

namespace PostFlow.Services;

public class VideoThumbnailService : IVideoThumbnailService
{
    private readonly IStorageService _storageService;
    private readonly ILogger<VideoThumbnailService> _logger;

    public VideoThumbnailService(IStorageService storageService, ILogger<VideoThumbnailService> logger)
    {
        _storageService = storageService;
        _logger = logger;
    }

    public async Task<string?> GenerateAndUploadThumbnailAsync(
        string userId,
        string videoSourcePathOrUrl,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(videoSourcePathOrUrl))
        {
            return null;
        }

        var tempJpg = Path.Combine(Path.GetTempPath(), $"postflow_thumb_{Guid.NewGuid():N}.jpg");
        try
        {
            var ffmpeg = GetFfmpegExecutable();
            var extracted = await TryExtractFrameAsync(ffmpeg, videoSourcePathOrUrl, tempJpg, "0.5", cancellationToken);
            if (!extracted)
            {
                // Fallback cho video cực ngắn (< 0.5s)
                extracted = await TryExtractFrameAsync(ffmpeg, videoSourcePathOrUrl, tempJpg, "0", cancellationToken);
            }

            if (!extracted || !File.Exists(tempJpg) || new FileInfo(tempJpg).Length == 0)
            {
                _logger.LogWarning("Không thể trích xuất ảnh bìa từ {Source}", videoSourcePathOrUrl);
                return null;
            }

            await using var stream = File.OpenRead(tempJpg);
            var objectKey = await _storageService.SaveFileAsync(
                stream,
                $"thumbnails/{userId}",
                $"{Guid.NewGuid():N}.jpg",
                "image/jpeg");

            _logger.LogInformation("Đã tạo ảnh bìa R2: {Key}", objectKey);
            return objectKey;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Lỗi khi tạo ảnh bìa từ {Source}, bỏ qua để không gián đoạn luồng video.", videoSourcePathOrUrl);
            return null;
        }
        finally
        {
            try
            {
                if (File.Exists(tempJpg)) File.Delete(tempJpg);
            }
            catch (IOException)
            {
                // ignore temp cleanup failure
            }
        }
    }

    private static async Task<bool> TryExtractFrameAsync(
        string ffmpeg,
        string input,
        string outputJpg,
        string seekSeconds,
        CancellationToken cancellationToken)
    {
        var result = await ExternalProcessRunner.RunAsync(
            ffmpeg,
            new[]
            {
                "-y",
                "-ss", seekSeconds,
                "-i", input,
                "-vframes", "1",
                "-vf", "scale='min(720,iw)':-2",
                "-q:v", "4",
                outputJpg
            },
            cancellationToken: cancellationToken);

        return result.Succeeded && File.Exists(outputJpg) && new FileInfo(outputJpg).Length > 0;
    }

    private static string GetFfmpegExecutable()
    {
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "Tools", "ffmpeg", "ffmpeg.exe"),
            Path.Combine(AppContext.BaseDirectory, "tools", "ffmpeg.exe"),
            Path.Combine(Directory.GetCurrentDirectory(), "Tools", "ffmpeg", "ffmpeg.exe"),
            Path.Combine(Directory.GetCurrentDirectory(), "tools", "ffmpeg.exe"),
        };

        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate)) return candidate;
        }

        return "ffmpeg";
    }
}
