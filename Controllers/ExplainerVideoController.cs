using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PostFlow.Filters;
using PostFlow.Models.DTOs.Requests;
using PostFlow.Services.Interfaces;

namespace PostFlow.Controllers
{
    [ApiController]
    [Route("api/explainer")]
    [Authorize]
    public class ExplainerVideoController : ControllerBase
    {
        private readonly IExplainerVideoService _explainerService;
        private readonly IImageGenerationService _imageGenerationService;

        public ExplainerVideoController(
            IExplainerVideoService explainerService,
            IImageGenerationService imageGenerationService)
        {
            _explainerService = explainerService;
            _imageGenerationService = imageGenerationService;
        }

        /// <summary>
        /// Bước 1: Khởi chạy tác vụ nghiên cứu chuyên sâu chủ đề ngầm qua Hangfire
        /// </summary>
        [HttpPost("research")]
        [RequireAiQuota]
        public IActionResult ResearchTopic([FromBody] ExplainerResearchRequest request)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous";
            var jobId = _explainerService.CreateResearchJob(userId, request);
            return Accepted(new { jobId, status = "Pending", message = "Đã tiếp nhận yêu cầu nghiên cứu chủ đề." });
        }

        /// <summary>
        /// Bước 2: Khởi chạy tác vụ sinh kịch bản phân cảnh ngầm qua Hangfire
        /// </summary>
        [HttpPost("storyboard")]
        [RequireAiQuota]
        public IActionResult GenerateStoryboard([FromBody] ExplainerRenderRequest request)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous";
            var jobId = _explainerService.CreateStoryboardJob(userId, request);
            return Accepted(new { jobId, status = "Pending", message = "Đã tiếp nhận yêu cầu sinh kịch bản phân cảnh." });
        }

        /// <summary>
        /// Bước 2b: Sinh ảnh minh họa các cảnh (chưa gọi TTS/Remotion) để người dùng duyệt trước
        /// </summary>
        [HttpPost("draft")]
        public IActionResult CreateDraft([FromBody] ExplainerRenderRequest request)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous";
            var jobId = _explainerService.CreateDraftJob(userId, request);
            return Accepted(new { jobId, status = "Pending", message = "Đã tiếp nhận yêu cầu sinh ảnh minh họa." });
        }

        /// <summary>
        /// Bước 2c: Sau khi duyệt ảnh xong, gọi TTS & đồng bộ timeline để bật Remotion Preview
        /// </summary>
        [HttpPost("prepare-preview")]
        public IActionResult PreparePreview([FromBody] ExplainerRenderRequest request)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous";
            var jobId = _explainerService.CreatePreparePreviewJob(userId, request);
            return Accepted(new { jobId, status = "Pending", message = "Đã tiếp nhận yêu cầu tạo giọng đọc & Remotion Preview." });
        }

        /// <summary>
        /// Tạo lại 1 ảnh (Background hoặc Entity tách nền) cho một cảnh cụ thể trước khi render MP4
        /// </summary>
        [HttpPost("scenes/{sceneId}/regenerate-image")]
        public async Task<IActionResult> RegenerateSceneImage(
            string sceneId,
            [FromBody] ExplainerRegenerateImageRequest request,
            CancellationToken cancellationToken)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous";
            var isEntity = string.Equals(request.Kind, "entity", StringComparison.OrdinalIgnoreCase);
            var styleAnchor = PostFlow.Services.ExplainerVideoBackgroundJobs.ResolveStyleAnchor(request.StylePackId);
            var url = await _imageGenerationService.GenerateSceneImageAsync(
                userId,
                request.Prompt,
                request.AspectRatio,
                isEntity,
                styleAnchor,
                request.Seed,
                cancellationToken);
            return Ok(new { sceneId, kind = request.Kind, url });
        }

        /// <summary>
        /// Bước 3: Đưa tác vụ Render Remotion Explainer Video vào hàng đợi Hangfire
        /// </summary>
        [HttpPost("render")]
        public IActionResult RenderVideo([FromBody] ExplainerRenderRequest request)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous";
            var jobId = _explainerService.CreateRenderJob(userId, request);
            return Accepted(new { jobId, status = "Pending", message = "Đã tiếp nhận yêu cầu render Explainer Video." });
        }

        /// <summary>
        /// Theo dõi tiến độ render thời gian thực
        /// </summary>
        [HttpGet("jobs/{jobId}")]
        public IActionResult GetJobStatus(string jobId)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous";
            var job = _explainerService.GetJobStatus(jobId, userId);
            if (job == null)
            {
                return NotFound(new { message = "Không tìm thấy tác vụ render." });
            }
            return Ok(job);
        }
    }
}

