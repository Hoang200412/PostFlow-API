using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PostFlow.Filters;
using PostFlow.Models.DTOs.Requests;
using PostFlow.Models.DTOs.Responses;
using PostFlow.Services.Interfaces;

namespace PostFlow.Controllers;

[Authorize]
[ApiController]
[Route("api/posts")]
public class PostsController : ControllerBase
{
    private readonly IPostService _postService;
    private readonly IStorageService _storageService;

    public PostsController(IPostService postService, IStorageService storageService)
    {
        _postService = postService;
        _storageService = storageService;
    }

    private string? CurrentUserId => User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    [HttpPost("upload-reference-image")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> UploadReferenceImage([FromForm] ImageUploadRequest request)
    {
        if (string.IsNullOrEmpty(CurrentUserId)) return Unauthorized();
        if (request.File == null || request.File.Length == 0)
        {
            return BadRequest(new { message = "Vui lòng chọn file hình ảnh hợp lệ." });
        }

        if (request.File.Length > 10 * 1024 * 1024)
        {
            return BadRequest(new { message = "Ảnh mẫu không được vượt quá 10MB." });
        }

        var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp" };
        var extension = Path.GetExtension(request.File.FileName).ToLowerInvariant();
        if (!allowedExtensions.Contains(extension))
        {
            return BadRequest(new { message = "Chỉ chấp nhận định dạng ảnh (.jpg, .jpeg, .png, .webp)." });
        }

        var folderName = $"posts/{CurrentUserId}/refs/{DateTime.UtcNow:yyyy}/{DateTime.UtcNow:MM}";
        var fileName = $"{Guid.NewGuid():N}{extension}";

        using var stream = request.File.OpenReadStream();
        var relativePath = await _storageService.SaveFileAsync(stream, folderName, fileName, request.File.ContentType);
        var publicUrl = await _storageService.GeneratePresignedDownloadUrlAsync(relativePath, 24 * 365);

        return Ok(new { url = publicUrl, path = relativePath });
    }

    [HttpPost("generate")]
    [RequireAiQuota(AiQuotaType.Image)]
    public async Task<ActionResult<PostDto>> Generate([FromBody] GeneratePostRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(CurrentUserId)) return Unauthorized();
        return Ok(await _postService.GenerateAsync(CurrentUserId, request, cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<PostDto>>> GetList()
    {
        if (string.IsNullOrEmpty(CurrentUserId)) return Unauthorized();
        return Ok(await _postService.GetListAsync(CurrentUserId));
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<PostDto>> GetById(string id)
    {
        if (string.IsNullOrEmpty(CurrentUserId)) return Unauthorized();
        return Ok(await _postService.GetByIdAsync(CurrentUserId, id));
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<PostDto>> Update(string id, [FromBody] UpdatePostRequest request)
    {
        if (string.IsNullOrEmpty(CurrentUserId)) return Unauthorized();
        return Ok(await _postService.UpdateAsync(CurrentUserId, id, request));
    }

    [HttpPost("{id}/publish")]
    public async Task<ActionResult<PostDto>> Publish(string id, [FromBody] PublishPostRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(CurrentUserId)) return Unauthorized();
        return Ok(await _postService.PublishAsync(CurrentUserId, id, request, cancellationToken));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id)
    {
        if (string.IsNullOrEmpty(CurrentUserId)) return Unauthorized();
        await _postService.DeleteAsync(CurrentUserId, id);
        return NoContent();
    }
}
