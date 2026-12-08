using System;
using System.Collections.Generic;

namespace PostFlow.Models;

public class Post
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string UserId { get; set; } = string.Empty;
    public string Prompt { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public List<string> Hashtags { get; set; } = new();
    public string ImageUrl { get; set; } = string.Empty;
    public string? ReferenceImageUrl { get; set; }
    public string AspectRatio { get; set; } = "1:1";
    public string Status { get; set; } = "Draft";
    public DateTime? ScheduledAt { get; set; }
    public DateTime? PublishedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<PostPublishTarget> PublishResults { get; set; } = new();

    public virtual User? User { get; set; }
}

public class PostPublishTarget
{
    public string SocialAccountId { get; set; } = string.Empty;
    public string Platform { get; set; } = string.Empty;
    public string AccountName { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";
    public string? PlatformPostId { get; set; }
    public string? PlatformPostUrl { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime? PublishedAt { get; set; }
}
