using System.Threading;
using System.Threading.Tasks;

namespace PostFlow.Services.Interfaces;

public interface IVideoThumbnailService
{
    /// <summary>
    /// Trích xuất ảnh bìa (frame đầu tiên) từ file video local hoặc URL bằng FFmpeg rồi lưu lên R2.
    /// Trả về object key trên R2, hoặc null nếu thất bại (không làm lỗi luồng chính).
    /// </summary>
    Task<string?> GenerateAndUploadThumbnailAsync(
        string userId,
        string videoSourcePathOrUrl,
        CancellationToken cancellationToken = default);
}
