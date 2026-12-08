using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PostFlow.Data;
using PostFlow.Exceptions;
using PostFlow.Models;
using PostFlow.Models.DTOs.Requests;
using PostFlow.Models.DTOs.Responses;
using PostFlow.Services.AI;
using PostFlow.Services.Interfaces;

namespace PostFlow.Services;

public class PostService : IPostService
{
    private readonly AppDbContext _context;
    private readonly IGeminiClient _geminiClient;
    private readonly IImageGenerationService _imageGenerationService;
    private readonly IEnumerable<IPostPublisher> _publishers;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly INotificationService _notificationService;
    private readonly IStorageService _storageService;
    private readonly ILogger<PostService> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public PostService(
        AppDbContext context,
        IGeminiClient geminiClient,
        IImageGenerationService imageGenerationService,
        IEnumerable<IPostPublisher> publishers,
        IBackgroundJobClient backgroundJobClient,
        INotificationService notificationService,
        IStorageService storageService,
        ILogger<PostService> logger)
    {
        _context = context;
        _geminiClient = geminiClient;
        _imageGenerationService = imageGenerationService;
        _publishers = publishers;
        _backgroundJobClient = backgroundJobClient;
        _notificationService = notificationService;
        _storageService = storageService;
        _logger = logger;
    }

    public async Task<PostDto> GenerateAsync(string userId, GeneratePostRequest request, CancellationToken cancellationToken = default)
    {
        var contentTask = GenerateContentAsync(request, cancellationToken);
        var imageTask = _imageGenerationService.GenerateImageUrlAsync(
            userId,
            request.Prompt,
            request.AspectRatio,
            request.ImageStyle,
            request.ReferenceImageUrl,
            cancellationToken);

        await Task.WhenAll(contentTask, imageTask);
        var content = await contentTask;
        var imageUrl = await imageTask;

        var post = new Post
        {
            UserId = userId,
            Prompt = request.Prompt.Trim(),
            Title = content.Title.Trim(),
            Content = content.Content.Trim(),
            Hashtags = content.Hashtags ?? new List<string>(),
            ImageUrl = imageUrl,
            ReferenceImageUrl = string.IsNullOrWhiteSpace(request.ReferenceImageUrl) ? null : request.ReferenceImageUrl.Trim(),
            AspectRatio = request.AspectRatio,
            Status = "Draft",
            CreatedAt = DateTime.UtcNow
        };

        _context.Posts.Add(post);
        await _context.SaveChangesAsync(cancellationToken);
        return PostDto.From(post);
    }

    public async Task<IEnumerable<PostDto>> GetListAsync(string userId)
    {
        var posts = await _context.Posts
            .AsNoTracking()
            .Where(post => post.UserId == userId)
            .OrderByDescending(post => post.CreatedAt)
            .ToListAsync();
        return posts.Select(PostDto.From);
    }

    public async Task<PostDto> GetByIdAsync(string userId, string id)
    {
        var post = await FindOwnedPostAsync(userId, id);
        return PostDto.From(post);
    }

    public async Task<PostDto> UpdateAsync(string userId, string id, UpdatePostRequest request)
    {
        var post = await FindOwnedPostAsync(userId, id);
        if (request.Title != null) post.Title = request.Title.Trim();
        if (request.Content != null) post.Content = request.Content.Trim();
        if (request.Hashtags != null) post.Hashtags = request.Hashtags;
        if (request.ImageUrl != null) post.ImageUrl = request.ImageUrl.Trim();
        if (request.Status != null) post.Status = request.Status;

        await _context.SaveChangesAsync();
        return PostDto.From(post);
    }

    public async Task<PostDto> PublishAsync(string userId, string id, PublishPostRequest request, CancellationToken cancellationToken = default)
    {
        var post = await FindOwnedPostAsync(userId, id);

        var accounts = await _context.SocialAccounts
            .Where(a => a.UserId == userId && a.IsActive && request.SocialAccountIds.Contains(a.Id))
            .ToListAsync(cancellationToken);

        var supportedAccounts = accounts
            .Where(a => a.Platform == PlatformType.FacebookReels || a.Platform == PlatformType.TikTok)
            .ToList();

        if (supportedAccounts.Count == 0)
        {
            throw new BadRequestException("Vui lòng chọn ít nhất một tài khoản Facebook hoặc TikTok đang hoạt động.");
        }

        var caption = !string.IsNullOrWhiteSpace(request.CustomCaption)
            ? request.CustomCaption.Trim()
            : BuildDefaultCaption(post);

        var accountIds = supportedAccounts.Select(a => a.Id).ToList();

        if (request.ScheduledAt.HasValue && request.ScheduledAt.Value.ToUniversalTime() > DateTime.UtcNow.AddSeconds(30))
        {
            var scheduledUtc = request.ScheduledAt.Value.ToUniversalTime();
            post.Status = "Scheduled";
            post.ScheduledAt = scheduledUtc;
            post.PublishResults = supportedAccounts.Select(a => new PostPublishTarget
            {
                SocialAccountId = a.Id,
                Platform = a.Platform == PlatformType.FacebookReels ? "Facebook" : a.Platform.ToString(),
                AccountName = a.AccountName,
                Status = "Scheduled"
            }).ToList();

            await _context.SaveChangesAsync(cancellationToken);

            var delay = scheduledUtc - DateTime.UtcNow;
            _backgroundJobClient.Schedule<IPostService>(
                service => service.ExecutePublishAsync(userId, post.Id, caption, accountIds),
                delay);

            return PostDto.From(post);
        }

        await ExecutePublishAsync(userId, post.Id, caption, accountIds);
        var updated = await FindOwnedPostAsync(userId, id);
        return PostDto.From(updated);
    }

    public async Task ExecutePublishAsync(string userId, string postId, string caption, List<string> socialAccountIds)
    {
        var post = await _context.Posts.FirstOrDefaultAsync(p => p.Id == postId && p.UserId == userId);
        if (post == null) return;

        var accounts = await _context.SocialAccounts
            .Where(a => a.UserId == userId && socialAccountIds.Contains(a.Id))
            .ToListAsync();

        var results = new List<PostPublishTarget>();
        foreach (var account in accounts)
        {
            var platformLabel = account.Platform == PlatformType.FacebookReels ? "Facebook" : account.Platform.ToString();
            var publisher = _publishers.FirstOrDefault(p => p.Platform == account.Platform);
            if (publisher == null)
            {
                results.Add(new PostPublishTarget
                {
                    SocialAccountId = account.Id,
                    Platform = platformLabel,
                    AccountName = account.AccountName,
                    Status = "Failed",
                    ErrorMessage = $"Nền tảng {platformLabel} chưa được hỗ trợ đăng bài viết ảnh."
                });
                continue;
            }

            var outcome = await publisher.PublishAsync(post, caption, account);
            results.Add(new PostPublishTarget
            {
                SocialAccountId = account.Id,
                Platform = platformLabel,
                AccountName = account.AccountName,
                Status = outcome.Success ? "Published" : "Failed",
                PlatformPostId = outcome.PlatformPostId,
                PlatformPostUrl = outcome.PlatformPostUrl,
                ErrorMessage = outcome.ErrorMessage,
                PublishedAt = outcome.Success ? DateTime.UtcNow : null
            });
        }

        post.PublishResults = results;
        var anySucceeded = results.Any(r => r.Status == "Published");
        post.Status = anySucceeded ? "Published" : "Failed";
        if (anySucceeded)
        {
            post.PublishedAt = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync();

        var notifType = anySucceeded ? NotificationType.Success : NotificationType.Error;
        var notifTitle = anySucceeded ? "Đăng bài viết thành công" : "Đăng bài viết thất bại";
        var notifMsg = anySucceeded
            ? $"Bài viết \"{post.Title}\" đã được đăng lên {results.Count(r => r.Status == "Published")}/{results.Count} kênh."
            : $"Không thể đăng bài viết \"{post.Title}\": {results.FirstOrDefault()?.ErrorMessage}";

        await _notificationService.CreateNotificationAsync(userId, notifTitle, notifMsg, notifType, "/posts");
    }

    public async Task DeleteAsync(string userId, string id)
    {
        var post = await FindOwnedPostAsync(userId, id);
        if (!string.IsNullOrWhiteSpace(post.ImageUrl))
        {
            try
            {
                await _storageService.DeleteFileAsync(post.ImageUrl);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Không thể xóa ảnh R2 của Post {PostId}", id);
            }
        }

        _context.Posts.Remove(post);
        await _context.SaveChangesAsync();
    }

    private async Task<Post> FindOwnedPostAsync(string userId, string id) =>
        await _context.Posts.FirstOrDefaultAsync(post => post.Id == id && post.UserId == userId)
        ?? throw new NotFoundException($"Không tìm thấy bài viết với ID {id}");

    private async Task<GeneratedPostContent> GenerateContentAsync(GeneratePostRequest request, CancellationToken cancellationToken)
    {
        var systemInstruction = "Bạn là chuyên gia sáng tạo nội dung mạng xã hội tiếng Việt (Facebook, TikTok). Luôn trả về JSON đúng schema.";
        var prompt = $@"Dựa trên mô tả sau, hãy viết một tiêu đề thật thu hút và một bài viết mạng xã hội hoàn chỉnh, tự nhiên bằng tiếng Việt kèm hashtag phù hợp:
- Mô tả hình ảnh & chủ đề: {request.Prompt}
- Phong cách mong muốn: {(string.IsNullOrWhiteSpace(request.Tone) ? "tự nhiên, thu hút" : request.Tone)}";

        var json = await _geminiClient.GenerateJsonAsync(
            prompt,
            new GeminiRequestOptions(
                SystemInstruction: systemInstruction,
                ResponseSchema: GeminiSchemas.PostContent(),
                Temperature: 0.7,
                ThinkingBudget: 0),
            cancellationToken);

        return JsonSerializer.Deserialize<GeneratedPostContent>(json, JsonOptions)
            ?? throw new BadRequestException("Gemini AI trả về dữ liệu bài viết không hợp lệ.");
    }

    private static string BuildDefaultCaption(Post post)
    {
        var hashtags = post.Hashtags is { Count: > 0 }
            ? "\n\n" + string.Join(" ", post.Hashtags.Select(h => h.StartsWith("#") ? h : $"#{h}"))
            : string.Empty;

        return string.IsNullOrWhiteSpace(post.Title)
            ? $"{post.Content}{hashtags}".Trim()
            : $"{post.Title}\n\n{post.Content}{hashtags}".Trim();
    }

    private sealed class GeneratedPostContent
    {
        public string Title { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public List<string> Hashtags { get; set; } = new();
    }
}
