using System.Globalization;
using System.Text.RegularExpressions;
using PostFlow.Services.Interfaces;

namespace PostFlow.Services.Explainer
{
    public partial class NarrationAligner : INarrationAligner
    {
        private readonly ITtsService _ttsService;
        private readonly ILogger<NarrationAligner> _logger;

        public NarrationAligner(ITtsService ttsService, ILogger<NarrationAligner> logger)
        {
            _ttsService = ttsService;
            _logger = logger;
        }

        public async Task<NarrationAudio> SynthesizeAsync(
            string narrationText,
            VoiceOptions voice,
            string workDirectory,
            CancellationToken cancellationToken = default)
        {
            var audioPath = Path.Combine(workDirectory, "narration.mp3");

            await _ttsService.SynthesizeToFileAsync(
                narrationText,
                voice.Voice,
                voice.Rate,
                voice.Pitch,
                audioPath,
                cancellationToken);

            var totalSeconds = await ProbeDurationSecondsAsync(audioPath, cancellationToken);
            var words = EstimateWordTimings(narrationText, totalSeconds);

            _logger.LogInformation(
                "Đã sinh audio Explainer qua PostFlow-TTS (duration={Duration:F2}s, words={WordCount}).",
                totalSeconds,
                words.Count);

            return new NarrationAudio(audioPath, totalSeconds, words);
        }

        private async Task<double> ProbeDurationSecondsAsync(string audioPath, CancellationToken cancellationToken)
        {
            var ffprobe = GetFfprobeExecutable();
            try
            {
                var result = await ExternalProcessRunner.RunAsync(
                    ffprobe,
                    new[]
                    {
                        "-v", "error",
                        "-show_entries", "format=duration",
                        "-of", "default=noprint_wrappers=1:nokey=1",
                        audioPath
                    },
                    cancellationToken: cancellationToken);

                if (result.Succeeded &&
                    double.TryParse(result.StandardOutput.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) &&
                    seconds > 0)
                {
                    return seconds;
                }

                _logger.LogWarning("ffprobe không đọc được thời lượng audio ({Stderr}); dùng ước lượng theo số từ.", result.StandardError);
                return 0;
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Không chạy được ffprobe ({Ffprobe}); dùng ước lượng theo số từ.", ffprobe);
                return 0;
            }
        }

        /// <summary>
        /// Ước lượng phân bổ timestamp cho từng từ dựa trên tổng thời lượng audio và độ dài ký tự của từ.
        /// </summary>
        internal static List<SpokenWord> EstimateWordTimings(string text, double totalSeconds)
        {
            var tokens = WhitespaceRegex().Split(text.Trim())
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .ToList();

            if (tokens.Count == 0)
            {
                return new List<SpokenWord>();
            }

            var totalMs = totalSeconds > 0
                ? totalSeconds * 1000.0
                : tokens.Count * 380.0;

            var weights = tokens.Select(token =>
            {
                var coreLen = Math.Max(1, token.Count(char.IsLetterOrDigit));
                var punctuationPause = token.EndsWith('.') || token.EndsWith('!') || token.EndsWith('?') ? 2.5
                    : token.EndsWith(',') || token.EndsWith(';') || token.EndsWith(':') ? 1.2
                    : 0.0;
                return coreLen + punctuationPause;
            }).ToList();

            var totalWeight = weights.Sum();
            var words = new List<SpokenWord>(tokens.Count);
            var cursorMs = 0.0;

            for (var i = 0; i < tokens.Count; i++)
            {
                var durationMs = (weights[i] / totalWeight) * totalMs;
                var endMs = i == tokens.Count - 1 ? totalMs : cursorMs + durationMs;
                words.Add(new SpokenWord(tokens[i], Math.Round(cursorMs, 1), Math.Round(endMs, 1)));
                cursorMs = endMs;
            }

            return words;
        }

        private static string GetFfprobeExecutable()
        {
            var candidates = new[]
            {
                Path.Combine(AppContext.BaseDirectory, "Tools", "ffmpeg", "ffprobe.exe"),
                Path.Combine(AppContext.BaseDirectory, "tools", "ffprobe.exe"),
                Path.Combine(Directory.GetCurrentDirectory(), "Tools", "ffmpeg", "ffprobe.exe"),
                Path.Combine(Directory.GetCurrentDirectory(), "tools", "ffprobe.exe"),
            };

            foreach (var candidate in candidates)
            {
                if (File.Exists(candidate)) return candidate;
            }

            return "ffprobe";
        }

        [GeneratedRegex(@"\s+")]
        private static partial Regex WhitespaceRegex();
    }
}
