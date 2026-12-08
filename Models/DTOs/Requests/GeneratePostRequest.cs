using System.ComponentModel.DataAnnotations;

namespace PostFlow.Models.DTOs.Requests;

public class GeneratePostRequest
{
    [Required(ErrorMessage = "Mô tả hình ảnh/bài viết không được để trống.")]
    [StringLength(1000, ErrorMessage = "Mô tả không được vượt quá 1000 ký tự.")]
    public string Prompt { get; set; } = string.Empty;

    [Required(ErrorMessage = "Khung hình không được để trống.")]
    [StringLength(20, ErrorMessage = "Khung hình không hợp lệ.")]
    public string AspectRatio { get; set; } = "1:1";

    [StringLength(100, ErrorMessage = "Phong cách hình ảnh không hợp lệ.")]
    public string? ImageStyle { get; set; }

    [StringLength(200, ErrorMessage = "Tone bài viết không được vượt quá 200 ký tự.")]
    public string? Tone { get; set; } = "tự nhiên, thu hút";

    [Url(ErrorMessage = "Ảnh mẫu phải là URL hợp lệ.")]
    public string? ReferenceImageUrl { get; set; }
}
