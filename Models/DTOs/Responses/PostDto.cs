using System;
using System.Collections.Generic;
using PostFlow.Models;

namespace PostFlow.Models.DTOs.Responses;

public class PostDto
{
    public string Id { get; set; } = string.Empty;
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
    public DateTime CreatedAt { get; set; }
    public List<PostPublishTarget> PublishResults { get; set; } = new();

    public static PostDto From(Post post) => new()
    {
        Id = post.Id,
        UserId = post.UserId,
        Prompt = post.Prompt,
        Title = post.Title,
        Content = post.Content,
        Hashtags = post.Hashtags ?? new List<string>(),
        ImageUrl = post.ImageUrl,
        ReferenceImageUrl = post.ReferenceImageUrl,
        AspectRatio = post.AspectRatio,
        Status = post.Status,
        ScheduledAt = post.ScheduledAt,
        PublishedAt = post.PublishedAt,
        CreatedAt = post.CreatedAt,
        PublishResults = post.PublishResults ?? new List<PostPublishTarget>()
    };
}
