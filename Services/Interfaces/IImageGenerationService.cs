using System.Threading;
using System.Threading.Tasks;

namespace PostFlow.Services.Interfaces;

public interface IImageGenerationService
{
    Task<string> GenerateImageUrlAsync(
        string userId,
        string prompt,
        string aspectRatio,
        string? style = null,
        string? referenceImageUrl = null,
        CancellationToken cancellationToken = default);

    Task<string> GenerateSceneImageAsync(
        string userId,
        string prompt,
        string aspectRatio,
        bool isEntity = false,
        string? styleAnchor = null,
        long? seed = null,
        CancellationToken cancellationToken = default);
}
