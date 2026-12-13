using System.Threading;
using System.Threading.Tasks;

namespace PostFlow.Services.Interfaces;

public interface ICloudflareAiClient
{
    bool IsEnabled { get; }

    Task<byte[]> GenerateImageAsync(
        string prompt,
        CancellationToken cancellationToken = default);
}
