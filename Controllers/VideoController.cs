using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using Hangfire;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using PostFlow.Configuration;
using PostFlow.Filters;
using PostFlow.Models.DTOs.Requests;
using PostFlow.Models.DTOs.Responses;
using PostFlow.Services;
using PostFlow.Services.Interfaces;
using PostFlow.Services.StockVideo;

namespace PostFlow.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/videos")]
    public class VideoController : ControllerBase
    {
        private readonly IVideoAssetService _videoAssetService;
        private readonly IScriptGenerationService _scriptGenService;
        private readonly IVideoCreationSessionService _sessionService;
        private readonly IStorageService _storageService;
        private readonly IBackgroundJobClient _backgroundJobClient;
        private readonly IScriptJobManager _scriptJobManager;
        private readonly IVoiceoverJobManager _voiceoverJobManager;
        private readonly IDubVideoJobManager _dubVideoJobManager;
        private readonly IVideoGenerationService _videoGenService;
        private readonly ITtsService _ttsService;
        private readonly IStockVideoProvider _stockVideoProvider;
        private readonly IMediaLibraryService _mediaLibrary;
        private readonly StockVideoSettings _stockSettings;

        public VideoController(
            IVideoAssetService videoAssetService, 
            IScriptGenerationService scriptGenService,
            IVideoCreationSessionService sessionService,
            IStorageService storageService,
            IBackgroundJobClient backgroundJobClient,
            IScriptJobManager scriptJobManager,
            IVoiceoverJobManager voiceoverJobManager,
            IDubVideoJobManager dubVideoJobManager,
            IVideoGenerationService videoGenService,
            ITtsService ttsService,
            IStockVideoProvider stockVideoProvider,
            IMediaLibraryService mediaLibrary,
            IOptions<StockVideoSettings> stockSettings)
        {
            _videoAssetService = videoAssetService;
            _scriptGenService = scriptGenService;
            _sessionService = sessionService;
            _storageService = storageService;
            _backgroundJobClient = backgroundJobClient;
            _scriptJobManager = scriptJobManager;
            _voiceoverJobManager = voiceoverJobManager;
            _dubVideoJobManager = dubVideoJobManager;
            _videoGenService = videoGenService;
            _ttsService = ttsService;
            _stockVideoProvider = stockVideoProvider;
            _mediaLibrary = mediaLibrary;
            _stockSettings = stockSettings.Value;
        }

        private string? GetCurrentUserId() =>
            User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        /// <summary>
        /// API Lấy phiên tạo video dở gần nhất của người dùng
        /// </summary>
        [HttpGet("creation-session")]
        public async Task<IActionResult> GetCreationSession()
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var session = await _sessionService.GetSessionAsync(userId);
            return Ok(new { hasActiveSession = session != null, session });
        }

        /// <summary>
        /// API Lưu hoặc cập nhật phiên tạo video của người dùng
        /// </summary>
        [HttpPut("creation-session")]
        public async Task<IActionResult> UpsertCreationSession([FromBody] UpsertCreationSessionRequest request)
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var session = await _sessionService.UpsertSessionAsync(userId, request);
            return Ok(session);
        }

        /// <summary>
        /// API Xóa phiên tạo video của người dùng (khi reset/tạo mới)
        /// </summary>
        [HttpDelete("creation-session")]
        public async Task<IActionResult> DeleteCreationSession()
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            await _sessionService.DeleteSessionAsync(userId);
            return NoContent();
        }

        /// <summary>
        /// API Lấy danh sách video tài sản của người dùng (Có phân trang)
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<PagedResult<VideoAssetDto>>> GetList([FromQuery] int page = 1, [FromQuery] int limit = 10)
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var result = await _videoAssetService.GetListAsync(userId, page, limit);
            return Ok(result);
        }

        /// <summary>
        /// API Lấy thông tin chi tiết một video theo ID
        /// </summary>
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(string id)
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var video = await _videoAssetService.GetByIdAsync(userId, id);
            return Ok(video);
        }

        /// <summary>
        /// API Cập nhật thông tin video tài sản (Tiêu đề, mô tả, tags)
        /// </summary>
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(string id, [FromBody] VideoUpdateRequest request)
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var updated = await _videoAssetService.UpdateAsync(userId, id, request);
            return Ok(updated);
        }

        /// <summary>
        /// API Tải lên file video trực tiếp vào thư viện
        /// </summary>
        [HttpPost("upload")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(500L * 1024 * 1024)]
        [RequestFormLimits(MultipartBodyLengthLimit = 500L * 1024 * 1024)]
        public async Task<IActionResult> Upload([FromForm] VideoUploadRequest request)
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var video = await _videoAssetService.UploadVideoAsync(userId, request.File, request.Title, request.Description, request.GetTagList(), request.DurationSeconds, request.Thumbnail);
            return Ok(video);
        }

        /// <summary>
        /// API Tải lên hình ảnh mẫu hoặc hình ảnh phân cảnh (Sample / Scene Image)
        /// </summary>
        [HttpPost("upload-image")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> UploadImage([FromForm] ImageUploadRequest request)
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            if (request.File == null || request.File.Length == 0)
            {
                return BadRequest(new { message = "Vui lòng chọn file hình ảnh hợp lệ." });
            }

            var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
            var extension = Path.GetExtension(request.File.FileName).ToLowerInvariant();
            if (!allowedExtensions.Contains(extension))
            {
                return BadRequest(new { message = "Chỉ chấp nhận định dạng hình ảnh (.jpg, .jpeg, .png, .webp, .gif)." });
            }

            var folderName = $"images/{userId}/{DateTime.UtcNow:yyyy}/{DateTime.UtcNow:MM}";
            var fileName = $"{Guid.NewGuid():N}{extension}";

            using var stream = request.File.OpenReadStream();
            var relativePath = await _storageService.SaveFileAsync(stream, folderName, fileName, request.File.ContentType);
            var publicUrl = await _storageService.GeneratePresignedDownloadUrlAsync(relativePath, 24 * 365);

            return Ok(new
            {
                url = publicUrl,
                path = relativePath,
                fileName = request.File.FileName,
                size = request.File.Length
            });
        }

        /// <summary>
        /// API Tải lên file âm thanh (nhạc nền BGM hoặc audio tùy chỉnh)
        /// </summary>
        [HttpPost("upload-audio")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> UploadAudio([FromForm] AudioUploadRequest request)
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            if (request.File == null || request.File.Length == 0)
            {
                return BadRequest(new { message = "Vui lòng chọn file âm thanh hợp lệ." });
            }

            var allowedExtensions = new[] { ".mp3", ".wav", ".m4a", ".aac", ".ogg" };
            var extension = Path.GetExtension(request.File.FileName).ToLowerInvariant();
            if (!allowedExtensions.Contains(extension))
            {
                return BadRequest(new { message = "Chỉ chấp nhận định dạng âm thanh (.mp3, .wav, .m4a, .aac, .ogg)." });
            }

            var folderName = $"audio/bgm/{userId}/{DateTime.UtcNow:yyyy}/{DateTime.UtcNow:MM}";
            var fileName = $"{Guid.NewGuid():N}{extension}";

            using var stream = request.File.OpenReadStream();
            var relativePath = await _storageService.SaveFileAsync(stream, folderName, fileName, request.File.ContentType);
            var publicUrl = await _storageService.GeneratePresignedDownloadUrlAsync(relativePath, 24 * 365);

            return Ok(new
            {
                url = publicUrl,
                path = relativePath,
                fileName = request.File.FileName,
                size = request.File.Length
            });
        }

        /// <summary>
        /// API Xóa video tài sản theo ID (Xóa file vật lý và dữ liệu DB)
        /// </summary>
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(string id)
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            await _videoAssetService.DeleteAsync(userId, id);
            return NoContent();
        }

        /// <summary>
        /// API Xóa hàng loạt video tài sản theo danh sách ID
        /// </summary>
        [HttpDelete("batch")]
        public async Task<IActionResult> BatchDelete([FromBody] BatchDeleteRequest request)
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            await _videoAssetService.BatchDeleteAsync(userId, request.Ids);
            return NoContent();
        }

        /// <summary>
        /// API Sinh kịch bản video AI theo chủ đề và Content DNA (Structured JSON) đưa vào Background Job
        /// </summary>
        [HttpPost("generate-script")]
        [RequireAiQuota]
        public IActionResult GenerateScript([FromBody] GenerateScriptRequest request)
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var jobId = Guid.NewGuid().ToString();
            _scriptJobManager.CreateJob(jobId, userId);

            var requestJson = JsonSerializer.Serialize(request);
            _backgroundJobClient.Enqueue<IBackgroundJobs>(j =>
                j.GenerateScriptJobAsync(jobId, userId, requestJson));

            return Accepted(new { jobId, status = "Pending" });
        }

        /// <summary>
        /// API Lấy trạng thái của Job sinh kịch bản AI
        /// </summary>
        [HttpGet("generate-script/status/{jobId}")]
        public IActionResult GetScriptJobStatus(string jobId)
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var job = _scriptJobManager.GetJob(jobId, userId);
            if (job == null)
            {
                return NotFound(new { message = "Không tìm thấy tác vụ sinh kịch bản hoặc đã hết hạn." });
            }

            return Ok(job);
        }

        /// <summary>
        /// API Sinh video tự động bằng AI theo chủ đề và Content DNA
        /// </summary>
        [HttpPost("generate")]
        public async Task<IActionResult> Generate([FromBody] VideoGenerateRequest request)
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var result = await _videoAssetService.GenerateAsync(userId, request);
            return Accepted(result);
        }

        /// <summary>
        /// API Lấy Presigned URL để chuẩn bị upload file video lớn
        /// </summary>
        [HttpPost("presigned-upload")]
        public async Task<IActionResult> GetPresignedUploadUrl([FromBody] PresignedUploadRequest request)
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var result = await _videoAssetService.GetPresignedUploadUrlAsync(userId, request, Request.Scheme, Request.Host.ToString());
            return Ok(result);
        }

        /// <summary>
        /// API Tải luồng Binary file video lên hệ thống lưu trữ server
        /// </summary>
        [AllowAnonymous]
        [HttpPut("upload-binary/{videoId}")]
        [RequestSizeLimit(500L * 1024 * 1024)]
        public async Task<IActionResult> UploadBinary(string videoId)
        {
            var result = await _videoAssetService.UploadBinaryAsync(videoId, Request.Body);
            return Ok(result);
        }

        /// <summary>
        /// API Xác nhận tải video lên hoàn tất
        /// </summary>
        [HttpPost("upload-confirm")]
        public async Task<IActionResult> UploadConfirm([FromBody] UploadConfirmRequest request)
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var result = await _videoAssetService.UploadConfirmAsync(userId, request);
            return Created($"/api/videos/{request.VideoId}", result);
        }

        /// <summary>
        /// API Sinh âm thanh lồng tiếng mẫu (TTS preview) từ văn bản đưa vào Background Job
        /// </summary>
        [HttpPost("voiceover-preview")]
        public IActionResult GenerateVoiceoverPreview([FromBody] GenerateVoiceoverRequest request)
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var jobId = Guid.NewGuid().ToString();
            _voiceoverJobManager.CreateJob(jobId, userId);

            var requestJson = JsonSerializer.Serialize(request);
            _backgroundJobClient.Enqueue<IBackgroundJobs>(j =>
                j.GenerateVoiceoverJobAsync(jobId, userId, requestJson));

            return Accepted(new { jobId, status = "Pending" });
        }

        /// <summary>
        /// API Lấy trạng thái của Job sinh giọng đọc mẫu
        /// </summary>
        [HttpGet("voiceover-preview/status/{jobId}")]
        public IActionResult GetVoiceoverJobStatus(string jobId)
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var job = _voiceoverJobManager.GetJob(jobId, userId);
            if (job == null)
            {
                return NotFound(new { message = "Không tìm thấy tác vụ sinh giọng đọc hoặc đã hết hạn." });
            }

            return Ok(job);
        }

        /// <summary>
        /// API Lồng tiếng vào video (thay thế hoặc hòa trộn với âm thanh gốc)
        /// </summary>
        [HttpPost("dub")]
        public IActionResult DubVideo([FromBody] DubVideoRequest request)
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var jobId = Guid.NewGuid().ToString();
            _dubVideoJobManager.CreateJob(jobId, userId);
            var requestJson = JsonSerializer.Serialize(request);
            _backgroundJobClient.Enqueue<IBackgroundJobs>(job =>
                job.DubVideoJobAsync(jobId, userId, requestJson));

            return Accepted(new { jobId, status = "Pending" });
        }

        [HttpGet("dub/status/{jobId}")]
        public IActionResult GetDubVideoJobStatus(string jobId)
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var job = _dubVideoJobManager.GetJob(jobId, userId);
            return job == null
                ? NotFound(new { message = "Không tìm thấy tác vụ lồng tiếng hoặc đã hết hạn." })
                : Ok(job);
        }

        /// <summary>
        /// API Lấy danh sách giọng đọc TTS đang bật (User UI chỉ giao tiếp với BE, không gọi trực tiếp sang PostFlow-TTS)
        /// </summary>
        [HttpGet("voices")]
        public async Task<IActionResult> GetVoices()
        {
            var voices = await _ttsService.GetVoicesAsync(activeOnly: true);
            return Ok(voices);
        }

        /// <summary>
        /// Tìm kiếm video stock (Pexels hoặc thư viện nội bộ) phục vụ ghép lồng tiếng
        /// </summary>
        [HttpGet("stock/search")]
        public async Task<IActionResult> SearchStockVideos([FromQuery] SearchStockVideoRequest request, CancellationToken cancellationToken)
        {
            if (string.IsNullOrEmpty(GetCurrentUserId())) return Unauthorized();

            if (string.Equals(_stockSettings.Provider, "Internal", StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrWhiteSpace(_stockSettings.PexelsApiKey))
            {
                return Ok(await _mediaLibrary.SearchVideosAsync(request, cancellationToken));
            }

            try
            {
                var result = await _stockVideoProvider.SearchAsync(request, cancellationToken);
                if (result.Items.Count > 0) return Ok(result);
            }
            catch (HttpRequestException) { }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested) { }

            var fallback = await _mediaLibrary.SearchVideosAsync(request, cancellationToken);
            fallback.FallbackUsed = true;
            return Ok(fallback);
        }
    }
}
