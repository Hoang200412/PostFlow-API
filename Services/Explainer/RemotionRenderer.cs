using System.Text.Json;
using System.Text.Json.Serialization;
using PostFlow.Models.DTOs.Requests;
using PostFlow.Services.Interfaces;

namespace PostFlow.Services.Explainer
{
    public class RemotionRenderer : IRemotionRenderer
    {
        private const string PublicDirectoryName = "public";
        private const string TempAudioDirectoryName = "temp_audio";
        private const string PortraitAspectRatio = "9:16";

        private static readonly JsonSerializerOptions PropsJsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        private readonly ExplainerToolLocator _tools;
        private readonly ILogger<RemotionRenderer> _logger;

        public RemotionRenderer(ExplainerToolLocator tools, ILogger<RemotionRenderer> logger)
        {
            _tools = tools;
            _logger = logger;
        }

        public string StageAudio(string jobId, string sourceAudioPath)
        {
            var directory = Path.Combine(_tools.RemotionEnginePath, PublicDirectoryName, TempAudioDirectoryName);
            Directory.CreateDirectory(directory);
            File.Copy(sourceAudioPath, Path.Combine(directory, AudioFileName(jobId)), overwrite: true);

            return $"{TempAudioDirectoryName}/{AudioFileName(jobId)}";
        }

        public void ReleaseAudio(string jobId)
        {
            var path = Path.Combine(_tools.RemotionEnginePath, PublicDirectoryName, TempAudioDirectoryName, AudioFileName(jobId));
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (IOException ex)
            {
                _logger.LogWarning(ex, "Không thể xóa audio tạm của JobId {JobId}", jobId);
            }
        }

        public async Task RenderAsync(
            string aspectRatio,
            RemotionRenderProps props,
            string workDirectory,
            string outputMp4Path,
            CancellationToken cancellationToken = default)
        {
            var propsPath = Path.Combine(workDirectory, "remotion_props.json");
            await File.WriteAllTextAsync(propsPath, JsonSerializer.Serialize(props, PropsJsonOptions), cancellationToken);

            var composition = aspectRatio == PortraitAspectRatio ? "ExplainerPortrait" : "ExplainerLandscape";
            var (executable, prefixArgs) = ResolveRemotionCommand();
            var arguments = new List<string>(prefixArgs)
            {
                "render", "src/index.ts", composition, outputMp4Path,
                $"--props={propsPath}",
                $"--frames=0-{props.DurationInFrames - 1}",
                "--gl=angle"
            };

            var result = await ExternalProcessRunner.RunAsync(
                executable,
                arguments,
                workingDirectory: _tools.RemotionEnginePath,
                prependToPath: _tools.NodeDirectory,
                cancellationToken: cancellationToken);

            if (!result.Succeeded || !File.Exists(outputMp4Path))
            {
                _logger.LogError("Remotion render thất bại (exit {ExitCode}). Stderr: {Stderr}. Stdout: {Stdout}",
                    result.ExitCode, result.StandardError, result.StandardOutput);
                throw new InvalidOperationException($"Lỗi kết xuất Remotion: {result.StandardError}");
            }
        }

        private (string Executable, string[] PrefixArgs) ResolveRemotionCommand()
        {
            var localBin = Path.Combine(
                _tools.RemotionEnginePath,
                "node_modules",
                ".bin",
                OperatingSystem.IsWindows() ? "remotion.cmd" : "remotion");

            if (File.Exists(localBin))
            {
                return (localBin, Array.Empty<string>());
            }

            var npxName = OperatingSystem.IsWindows() ? "npx.cmd" : "npx";
            var nodeDirectory = _tools.NodeDirectory;
            if (nodeDirectory != null)
            {
                var npxPath = Path.Combine(nodeDirectory, npxName);
                if (File.Exists(npxPath))
                {
                    return (npxPath, new[] { "remotion" });
                }
            }

            return (npxName, new[] { "remotion" });
        }

        private static string AudioFileName(string jobId) => $"{jobId}.mp3";
    }
}
