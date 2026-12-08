using System.Threading;
using System.Threading.Tasks;
using PostFlow.Models;

namespace PostFlow.Services.Interfaces;

public sealed record PostPublishOutcome(
    bool Success,
    string? PlatformPostId = null,
    string? PlatformPostUrl = null,
    string? ErrorMessage = null);

public interface IPostPublisher
{
    PlatformType Platform { get; }

    Task<PostPublishOutcome> PublishAsync(
        Post post,
        string caption,
        SocialAccount account,
        CancellationToken cancellationToken = default);
}
