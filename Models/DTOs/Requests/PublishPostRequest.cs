using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace PostFlow.Models.DTOs.Requests;

public class PublishPostRequest
{
    [Required(ErrorMessage = "Vui lòng chọn ít nhất một tài khoản mạng xã hội.")]
    [MinLength(1, ErrorMessage = "Vui lòng chọn ít nhất một tài khoản mạng xã hội.")]
    public List<string> SocialAccountIds { get; set; } = new();

    public DateTime? ScheduledAt { get; set; }

    [StringLength(5000, ErrorMessage = "Nội dung tùy chỉnh không được vượt quá 5000 ký tự.")]
    public string? CustomCaption { get; set; }
}
