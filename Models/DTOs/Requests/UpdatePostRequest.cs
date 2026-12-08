using System.Collections.Generic;

namespace PostFlow.Models.DTOs.Requests;

public class UpdatePostRequest
{
    public string? Title { get; set; }
    public string? Content { get; set; }
    public List<string>? Hashtags { get; set; }
    public string? ImageUrl { get; set; }
    public string? Status { get; set; }
}
