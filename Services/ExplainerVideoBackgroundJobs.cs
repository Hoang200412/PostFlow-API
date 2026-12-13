using System.Text.Json;
using PostFlow.Data;
using PostFlow.Models;
using PostFlow.Models.DTOs.Requests;
using PostFlow.Services.Explainer;
using PostFlow.Services.Interfaces;

namespace PostFlow.Services
{
    /// <summary>
    /// Các tác vụ nền (Hangfire) của Explainer Video. Tên lớp, namespace và chữ ký phương thức public
    /// được giữ nguyên vì Hangfire lưu chúng trong hàng đợi.
    /// </summary>
    public class ExplainerVideoBackgroundJobs
    {
        private const int MinimumTotalFrames = 90;
        // Đệm 0.5 giây cuối để audio kết thúc tự nhiên, không bị cụt câu.
        private const double TailPaddingSeconds = 0.5;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        private readonly AppDbContext _context;
        private readonly IStorageService _storageService;
        private readonly ExplainerVideoJobManager _jobManager;
        private readonly IExplainerVideoService _explainerService;
        private readonly INarrationAligner _ttsAligner;
        private readonly IImageGenerationService _imageGenerationService;
        private readonly IRemotionRenderer _renderer;
        private readonly IAiQuotaService _aiQuotaService;
        private readonly IVideoThumbnailService _thumbnailService;
        private readonly ILogger<ExplainerVideoBackgroundJobs> _logger;

        public ExplainerVideoBackgroundJobs(
            AppDbContext context,
            IStorageService storageService,
            ExplainerVideoJobManager jobManager,
            IExplainerVideoService explainerService,
            INarrationAligner ttsAligner,
            IImageGenerationService imageGenerationService,
            IRemotionRenderer renderer,
            IAiQuotaService aiQuotaService,
            IVideoThumbnailService thumbnailService,
            ILogger<ExplainerVideoBackgroundJobs> logger)
        {
            _context = context;
            _storageService = storageService;
            _jobManager = jobManager;
            _explainerService = explainerService;
            _ttsAligner = ttsAligner;
            _imageGenerationService = imageGenerationService;
            _renderer = renderer;
            _aiQuotaService = aiQuotaService;
            _thumbnailService = thumbnailService;
            _logger = logger;
        }

        public Task ResearchTopicJobAsync(string jobId, string userId, string requestJson) =>
            RunAiJobAsync<ExplainerResearchRequest, Models.DTOs.Responses.ExplainerResearchResponse>(
                jobId, userId, requestJson,
                jobName: "nghiên cứu chủ đề",
                progressMessage: "Đang phân tích chuyên sâu chủ đề qua AI...",
                invalidRequestMessage: "Dữ liệu yêu cầu nghiên cứu không hợp lệ.",
                execute: _explainerService.ResearchTopicAsync,
                complete: _jobManager.CompleteResearch);

        public Task GenerateStoryboardJobAsync(string jobId, string userId, string requestJson) =>
            RunAiJobAsync<ExplainerRenderRequest, Models.DTOs.Responses.ExplainerStoryboardResponse>(
                jobId, userId, requestJson,
                jobName: "thiết kế phân cảnh",
                progressMessage: "Đang thiết kế kịch bản & phân cảnh chuyển động qua AI...",
                invalidRequestMessage: "Dữ liệu yêu cầu phân cảnh không hợp lệ.",
                execute: _explainerService.GenerateStoryboardAsync,
                complete: _jobManager.CompleteStoryboard);

        public async Task GenerateDraftJobAsync(string jobId, string userId, string requestJson)
        {
            var request = Deserialize<ExplainerRenderRequest>(requestJson);
            if (request == null)
            {
                _jobManager.Failed(jobId, "Dữ liệu yêu cầu tạo bản nháp không hợp lệ.");
                return;
            }

            try
            {
                var (scenes, stylePackId, voiceId) = await PrepareScenesWithMetaAsync(jobId, userId, request);
                var resolvedStylePack = stylePackId ?? request.StylePackId ?? "neon";
                if (!string.IsNullOrWhiteSpace(voiceId))
                {
                    request.Voice = voiceId;
                }

                InitializePendingAssetStates(scenes);
                RemotionRenderProps BuildSnapshot() =>
                    new(
                        Topic: request.Topic,
                        Category: request.Category ?? ExplainerCategories.Tech,
                        AspectRatio: request.AspectRatio,
                        DurationInFrames: Math.Max(MinimumTotalFrames, scenes.Sum(s => Math.Max(30, s.DurationInFrames))),
                        AudioPath: string.Empty,
                        Subtitles: Array.Empty<RemotionSubtitle>(),
                        Chapters: Array.Empty<RemotionChapter>(),
                        Scenes: scenes,
                        Theme: RemotionTheme.ForCategory(request.Category),
                        StylePackId: resolvedStylePack,
                        VoiceId: request.Voice);

                _jobManager.UpdateDraftProgress(
                    jobId,
                    "GeneratingAssets",
                    18,
                    $"Đang chuẩn bị sinh ảnh cho {scenes.Count} cảnh...",
                    BuildSnapshot());

                await PrepareSceneAssetsAsync(
                    jobId, userId, request, scenes, resolvedStylePack,
                    (percent, stepMsg) => _jobManager.UpdateDraftProgress(
                        jobId,
                        "GeneratingAssets",
                        percent,
                        stepMsg,
                        BuildSnapshot()));

                // Chỉ kết thúc bước ảnh để người dùng duyệt/sửa trước khi gọi PostFlow-TTS và Remotion.
                _jobManager.CompleteDraft(jobId, BuildSnapshot());
                _logger.LogInformation("Tạo ảnh Draft Explainer hoàn tất (chờ duyệt ảnh). JobId: {JobId}, Scenes: {Count}", jobId, scenes.Count);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi tạo ảnh Draft Explainer JobId: {JobId}", jobId);
                _jobManager.Failed(jobId, ex.Message);
            }
        }

        public async Task PreparePreviewJobAsync(string jobId, string userId, string requestJson)
        {
            var request = Deserialize<ExplainerRenderRequest>(requestJson);
            if (request?.DraftProps == null)
            {
                _jobManager.Failed(jobId, "Thiếu dữ liệu ảnh đã duyệt (DraftProps).");
                return;
            }

            var workDirectory = Path.Combine(Path.GetTempPath(), "postflow_explainer_preview", jobId);
            Directory.CreateDirectory(workDirectory);

            try
            {
                var approved = request.DraftProps;
                var scenes = approved.Scenes.ToList();
                if (!string.IsNullOrWhiteSpace(approved.VoiceId))
                {
                    request.Voice = approved.VoiceId;
                }

                var narration = await SynthesizeNarrationAsync(jobId, request, scenes, workDirectory);
                var timeline = BuildTimeline(jobId, scenes, narration);

                _jobManager.UpdateProgress(jobId, "UploadingAssets", 85, "Đang lưu audio preview lên lưu trữ...");
                var audioObjectKey = await SaveAudioToStorageAsync(userId, narration.Audio.AudioPath);
                var audioUrl = await _storageService.GeneratePresignedDownloadUrlAsync(audioObjectKey, 24 * 7);

                var subtitles = narration.Audio.Words
                    .Select(word => new RemotionSubtitle(word.Text, word.StartMs, word.EndMs))
                    .ToList();

                var readyProps = new RemotionRenderProps(
                    Topic: approved.Topic,
                    Category: approved.Category,
                    AspectRatio: approved.AspectRatio,
                    DurationInFrames: timeline.TotalFrames,
                    AudioPath: audioUrl,
                    Subtitles: subtitles,
                    Chapters: timeline.Chapters,
                    Scenes: scenes,
                    Theme: approved.Theme,
                    StylePackId: approved.StylePackId ?? request.StylePackId ?? "neon",
                    VoiceId: request.Voice);

                _jobManager.CompleteDraft(jobId, readyProps);
                _logger.LogInformation("Chuẩn bị Remotion Preview thành công. JobId: {JobId}", jobId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi chuẩn bị Remotion Preview JobId: {JobId}", jobId);
                _jobManager.Failed(jobId, ex.Message);
            }
            finally
            {
                CleanUp(jobId, workDirectory);
            }
        }

        public async Task RenderExplainerVideoAsync(string jobId, string userId, string requestJson)
        {
            var request = Deserialize<ExplainerRenderRequest>(requestJson);
            if (request == null)
            {
                _jobManager.Failed(jobId, "Dữ liệu yêu cầu render không hợp lệ.");
                return;
            }

            var workDirectory = Path.Combine(Path.GetTempPath(), "postflow_explainer", jobId);
            Directory.CreateDirectory(workDirectory);

            try
            {
                RemotionRenderProps props;
                int totalFrames;

                if (request.DraftProps != null)
                {
                    props = request.DraftProps;
                    totalFrames = props.DurationInFrames;
                }
                else
                {
                    var (scenes, stylePackId, voiceId) = await PrepareScenesWithMetaAsync(jobId, userId, request);
                    await PrepareSceneAssetsAsync(jobId, userId, request, scenes, stylePackId);
                    if (!string.IsNullOrWhiteSpace(voiceId)) request.Voice = voiceId;
                    var narration = await SynthesizeNarrationAsync(jobId, request, scenes, workDirectory);
                    var timeline = BuildTimeline(jobId, scenes, narration);

                    _jobManager.UpdateProgress(jobId, "PreparingProps", 65, "Đang khởi tạo tham số Remotion Engine...");
                    props = BuildRenderProps(jobId, request, scenes, narration, timeline, stylePackId);
                    totalFrames = timeline.TotalFrames;
                }

                _jobManager.UpdateProgress(jobId, "RenderingVideo", 75, "Đang kết xuất video Remotion 1080p bằng Chromium...");
                var videoPath = Path.Combine(workDirectory, "final_explainer.mp4");
                await _renderer.RenderAsync(request.AspectRatio, props, workDirectory, videoPath);

                _jobManager.UpdateProgress(jobId, "Uploading", 90, "Đang tải video hoàn chỉnh lên lưu trữ...");
                var asset = await SaveVideoAssetAsync(userId, request, videoPath, totalFrames);
                var downloadUrl = await _storageService.GeneratePresignedDownloadUrlAsync(asset.LocalFilePath);

                _jobManager.Completed(jobId, asset.Id, downloadUrl);
                _logger.LogInformation("Render Explainer Video thành công. JobId: {JobId}, VideoAssetId: {VideoId}", jobId, asset.Id);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi xử lý render Explainer Video JobId: {JobId}", jobId);
                _jobManager.Failed(jobId, ex.Message);
            }
            finally
            {
                CleanUp(jobId, workDirectory);
            }
        }

        // ───────────────────────── Các bước của pipeline render ─────────────────────────

        private async Task<(List<ExplainerSceneDto> Scenes, string? StylePackId, string? VoiceId)> PrepareScenesWithMetaAsync(
            string jobId, string userId, ExplainerRenderRequest request)
        {
            _jobManager.UpdateProgress(jobId, "Processing", 15, "Đang thiết kế kịch bản & phân cảnh chuyển động...");

            var scenes = request.CustomScenes ?? new List<ExplainerSceneDto>();
            string? stylePackId = request.StylePackId;
            string? voiceId = null;

            if (scenes.Count == 0)
            {
                var storyboard = await _explainerService.GenerateStoryboardAsync(userId, request);
                scenes = storyboard.Scenes;
                stylePackId ??= storyboard.StylePackId;
                voiceId = storyboard.VoiceId;
            }
            else if ((request.CharacterProfiles != null && request.CharacterProfiles.Count > 0) ||
                     !string.IsNullOrWhiteSpace(request.CharacterBible))
            {
                ExplainerVideoService.ApplyCharacterProfilesToScenes(scenes, request.CharacterProfiles, request.CharacterBible);
            }

            if (scenes.Count == 0)
            {
                throw new InvalidOperationException("Không thể tạo phân cảnh kịch bản.");
            }

            ExplainerSceneNormalizer.ApplyDefaults(scenes, request.Category);
            return (scenes, stylePackId, voiceId);
        }

        private static void InitializePendingAssetStates(List<ExplainerSceneDto> scenes)
        {
            foreach (var scene in scenes)
            {
                if (!string.IsNullOrWhiteSpace(scene.ImageUrl))
                {
                    scene.BgStatus = "done";
                }
                else if (!string.IsNullOrWhiteSpace(scene.BgPrompt))
                {
                    scene.BgStatus = "pending";
                }

                // Không còn tách nền Entity riêng; toàn bộ nhân vật & bối cảnh được sinh chung trong ảnh cảnh.
                scene.Entities = null;
            }
        }

        private async Task PrepareSceneAssetsAsync(
            string jobId,
            string userId,
            ExplainerRenderRequest request,
            List<ExplainerSceneDto> scenes,
            string? stylePackId,
            Action<int, string>? onDraftProgress = null)
        {
            var styleAnchor = ResolveStyleAnchor(stylePackId);
            var videoSeed = Random.Shared.NextInt64(1000, 999999);
            var isTech = ExplainerCategories.IsTech(ExplainerCategories.Normalize(request.Category))
                && !ExplainerPromptBuilder.IsStoryTopic(request.Topic, request.Category);

            if (isTech)
            {
                foreach (var s in scenes)
                {
                    s.BgPrompt = null;
                    s.ImageUrl = null;
                    s.BgStatus = null;
                }
            }
            else
            {
                // Đảm bảo mỗi cảnh story/ads luôn có bgPrompt để sinh ảnh minh họa theo từng cảnh
                foreach (var s in scenes)
                {
                    if (string.IsNullOrWhiteSpace(s.ImageUrl) && string.IsNullOrWhiteSpace(s.BgPrompt))
                    {
                        var hint = !string.IsNullOrWhiteSpace(s.Subtitle) ? s.Subtitle : s.Title;
                        s.BgPrompt = $"Atmospheric illustration scene depicting: {hint}, topic: {request.Topic}, cinematic lighting, wide establishing shot, rich environment detail, no text, no watermark";
                    }
                }
            }

            InitializePendingAssetStates(scenes);

            void Notify(int percent, string msg)
            {
                if (onDraftProgress != null) onDraftProgress(percent, msg);
                else _jobManager.UpdateProgress(jobId, "GeneratingAssets", percent, msg);
            }

            for (var i = 0; i < scenes.Count; i++)
            {
                var scene = scenes[i];
                var basePercent = 20 + (int)(25.0 * i / Math.Max(1, scenes.Count));

                if (string.IsNullOrWhiteSpace(scene.ImageUrl) && !string.IsNullOrWhiteSpace(scene.BgPrompt))
                {
                    scene.BgStatus = "generating";
                    Notify(basePercent, $"Đang vẽ ảnh minh họa cảnh {i + 1}/{scenes.Count}...");
                    try
                    {
                        scene.ImageUrl = await _imageGenerationService.GenerateSceneImageAsync(
                            userId, scene.BgPrompt, request.AspectRatio, isEntity: false, styleAnchor: styleAnchor, seed: videoSeed + i);
                        scene.BgStatus = "done";
                    }
                    catch (Exception ex)
                    {
                        scene.BgStatus = "error";
                        _logger.LogWarning(ex, "Bỏ qua ảnh cho cảnh {SceneId} do lỗi sinh ảnh.", scene.Id);
                    }
                    Notify(basePercent + 4, $"Hoàn tất ảnh cảnh {i + 1}/{scenes.Count}");
                }
            }
        }

        private async Task<string> SaveAudioToStorageAsync(string userId, string localAudioPath)
        {
            var ext = Path.GetExtension(localAudioPath).ToLowerInvariant();
            var contentType = ext == ".mp3" ? "audio/mpeg" : "audio/wav";
            var fileName = $"{Guid.NewGuid():N}{(string.IsNullOrEmpty(ext) ? ".wav" : ext)}";
            await using var stream = File.OpenRead(localAudioPath);
            return await _storageService.SaveFileAsync(stream, $"explainer-audio/{userId}", fileName, contentType);
        }

        internal static string ResolveStyleAnchor(string? stylePackId) => (stylePackId ?? "neon").ToLowerInvariant() switch
        {
            "paper" => "warm editorial watercolor and ink illustration, textured cream paper, soft natural lighting",
            "finance" => "sleek dark luxury 3d render, gold and emerald accents, dramatic studio lighting, sharp focus",
            "education" => "bright flat vector educational illustration, friendly rounded shapes, pastel magenta and violet palette",
            "newsroom" => "high contrast editorial photography, bold documentary lighting, crisp shadows, modern newsroom feel",
            "lifestyle" => "cozy lifestyle illustration, warm sunset golden hour tones, soft depth of field, inviting atmosphere",
            _ => "isometric 3d dark cyber tech illustration, glowing cyan and violet rim light, clean minimal background"
        };

        private async Task<SceneNarration> SynthesizeNarrationAsync(
            string jobId, ExplainerRenderRequest request, List<ExplainerSceneDto> scenes, string workDirectory)
        {
            _jobManager.UpdateProgress(jobId, "GeneratingAudio", 35, "Đang sinh giọng đọc tiếng Việt & đồng bộ thời gian từng từ...");

            // Làm sạch từng scene riêng để số từ mỗi scene khớp với những gì TTS thực sự đọc.
            var sceneTexts = scenes.Select(scene => NarrationHelper.Clean(scene.Narration)).ToList();
            var fullText = string.Join(" ", sceneTexts.Where(text => text.Length > 0));
            if (string.IsNullOrWhiteSpace(fullText))
            {
                fullText = NarrationHelper.Clean(request.Topic);
            }
            fullText = NarrationHelper.EnsureTerminalPunctuation(fullText);

            var audio = await _ttsAligner.SynthesizeAsync(
                fullText, new VoiceOptions(request.Voice, request.Rate, request.Pitch), workDirectory);

            return new SceneNarration(audio, sceneTexts.Select(NarrationHelper.CountWords).ToList());
        }

        private SceneTimeline BuildTimeline(string jobId, List<ExplainerSceneDto> scenes, SceneNarration narration)
        {
            _jobManager.UpdateProgress(jobId, "Aligning", 50, "Đang phân bổ nhịp phân cảnh theo audio...");

            var audioFrames = (int)Math.Ceiling((narration.Audio.TotalDurationSeconds + TailPaddingSeconds) * RemotionDefaults.Fps);
            var totalFrames = Math.Max(MinimumTotalFrames, audioFrames);

            var durations = SceneTimingAllocator.Allocate(
                narration.SceneWordCounts,
                narration.Audio.Words.Select(word => word.StartMs).ToList(),
                totalFrames,
                RemotionDefaults.Fps);

            var chapters = new List<RemotionChapter>(scenes.Count);
            var startFrame = 0;
            for (var i = 0; i < scenes.Count; i++)
            {
                scenes[i].DurationInFrames = durations[i];
                chapters.Add(new RemotionChapter($"c_{i + 1}", scenes[i].Title, startFrame, durations[i]));
                startFrame += durations[i];
            }

            // Tổng thực tế có thể lớn hơn totalFrames nếu scene cuối phải nâng lên mức tối thiểu.
            return new SceneTimeline(chapters, startFrame);
        }

        private RemotionRenderProps BuildRenderProps(
            string jobId, ExplainerRenderRequest request, List<ExplainerSceneDto> scenes,
            SceneNarration narration, SceneTimeline timeline, string? stylePackId = null)
        {
            var audioPath = _renderer.StageAudio(jobId, narration.Audio.AudioPath);
            var subtitles = narration.Audio.Words
                .Select(word => new RemotionSubtitle(word.Text, word.StartMs, word.EndMs))
                .ToList();

            return new RemotionRenderProps(
                Topic: request.Topic,
                Category: request.Category ?? ExplainerCategories.Tech,
                AspectRatio: request.AspectRatio,
                DurationInFrames: timeline.TotalFrames,
                AudioPath: audioPath,
                Subtitles: subtitles,
                Chapters: timeline.Chapters,
                Scenes: scenes,
                Theme: RemotionTheme.ForCategory(request.Category),
                StylePackId: stylePackId ?? request.StylePackId,
                VoiceId: request.Voice);
        }

        private async Task<VideoAsset> SaveVideoAssetAsync(
            string userId, ExplainerRenderRequest request, string videoPath, int totalFrames)
        {
            var asset = new VideoAsset
            {
                UserId = userId,
                Title = !string.IsNullOrWhiteSpace(request.Title) ? request.Title : $"Explainer: {request.Topic}",
                Description = $"Video đồ họa chuyển động Remotion giải thích chủ đề: {request.Topic}",
                Status = "Ready",
                DurationSeconds = (int)Math.Round((double)totalFrames / RemotionDefaults.Fps)
            };

            await using (var stream = File.OpenRead(videoPath))
            {
                asset.LocalFilePath = await _storageService.SaveFileAsync(
                    stream, $"videos/{userId}", $"{Guid.NewGuid():N}.mp4", "video/mp4");
            }

            asset.ThumbnailPath = await _thumbnailService.GenerateAndUploadThumbnailAsync(userId, videoPath);

            _context.VideoAssets.Add(asset);
            await _context.SaveChangesAsync();
            return asset;
        }

        private void CleanUp(string jobId, string workDirectory)
        {
            _renderer.ReleaseAudio(jobId);

            try
            {
                if (Directory.Exists(workDirectory)) Directory.Delete(workDirectory, recursive: true);
            }
            catch (IOException ex)
            {
                _logger.LogWarning(ex, "Không thể xóa thư mục tạm {WorkDirectory}", workDirectory);
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger.LogWarning(ex, "Không có quyền xóa thư mục tạm {WorkDirectory}", workDirectory);
            }
        }

        // ───────────────────────── Tiện ích dùng chung ─────────────────────────

        /// <summary>Khung chung cho tác vụ gọi AI: parse request → chạy → ghi kết quả / lỗi vào job manager.</summary>
        private async Task RunAiJobAsync<TRequest, TResult>(
            string jobId, string userId, string requestJson,
            string jobName, string progressMessage, string invalidRequestMessage,
            Func<string, TRequest, Task<TResult>> execute,
            Action<string, TResult> complete) where TRequest : class
        {
            try
            {
                _logger.LogInformation("Bắt đầu tác vụ nền {JobName}. JobId: {JobId}, UserId: {UserId}", jobName, jobId, userId);
                _jobManager.UpdateProgress(jobId, "Processing", 25, progressMessage);

                var request = Deserialize<TRequest>(requestJson);
                if (request == null)
                {
                    _jobManager.Failed(jobId, invalidRequestMessage);
                    await _aiQuotaService.RefundAsync(userId);
                    return;
                }

                complete(jobId, await execute(userId, request));
                _logger.LogInformation("Hoàn tất tác vụ nền {JobName}. JobId: {JobId}", jobName, jobId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi trong tác vụ nền {JobName}. JobId: {JobId}", jobName, jobId);
                _jobManager.Failed(jobId, ex.Message);

                // Lần gọi AI thất bại thì hoàn lại lượt đã trừ lúc nhận yêu cầu
                await _aiQuotaService.RefundAsync(userId);
            }
        }

        private static T? Deserialize<T>(string json) where T : class =>
            JsonSerializer.Deserialize<T>(json, JsonOptions);

        private sealed record SceneNarration(NarrationAudio Audio, IReadOnlyList<int> SceneWordCounts);

        private sealed record SceneTimeline(IReadOnlyList<RemotionChapter> Chapters, int TotalFrames);
    }
}
