using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace PostFlow.Models.DTOs.Requests
{
    public class ExplainerResearchRequest
    {
        [Required(ErrorMessage = "Chủ đề cần giải thích không được để trống.")]
        public string Topic { get; set; } = string.Empty;

        public string? Category { get; set; } = "tech"; // "tech", "story", "ads"

        public string? TargetAudience { get; set; } = "Người xem phổ thông / Lập trình viên trẻ";

        public string? Tone { get; set; } = "Chuyên nghiệp, cuốn hút, giàu dẫn chứng thực tế";

        public string? Language { get; set; } = "vi";
    }

    public class ExplainerRenderRequest
    {
        [Required(ErrorMessage = "Chủ đề không được để trống.")]
        public string Topic { get; set; } = string.Empty;

        public string? Category { get; set; } = "tech"; // "tech", "story", "ads"

        public string? Title { get; set; }

        public string? TargetDuration { get; set; }

        public string Voice { get; set; } = "diem_trinh";

        public string AspectRatio { get; set; } = "16:9"; // "16:9" or "9:16"

        public string Rate { get; set; } = "+0%";

        public string Pitch { get; set; } = "+0Hz";

        public string? StylePackId { get; set; }
        public string? CharacterBible { get; set; }
        public List<Models.DTOs.Responses.CharacterProfileDto>? CharacterProfiles { get; set; }

        /// <summary>Kết quả nghiên cứu ở bước trước; khi có, storyboard bám theo dữ kiện, hook và dàn ý trong đó.</summary>
        public ExplainerResearchDossierDto? ResearchDossier { get; set; }

        /// <summary>Hook mở đầu người dùng đã chọn ở bước nghiên cứu.</summary>
        public string? SelectedHook { get; set; }

        public List<ExplainerSceneDto>? CustomScenes { get; set; }

        /// <summary>Bản nháp đã duyệt từ FE; nếu có, bước render sẽ dùng trực tiếp mà không sinh lại kịch bản/ảnh/TTS.</summary>
        public PostFlow.Services.Interfaces.RemotionRenderProps? DraftProps { get; set; }
    }

    public class ExplainerResearchDossierDto
    {
        public string Topic { get; set; } = string.Empty;
        public string CoreDefinition { get; set; } = string.Empty;
        public List<string> KeyFacts { get; set; } = new();
        public List<string> CommonMisconceptions { get; set; } = new();
        public List<string> RecommendedHooks { get; set; } = new();
        public List<ExplainerChapterDto> Chapters { get; set; } = new();
    }

    public class ExplainerChapterDto
    {
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string LayoutType { get; set; } = "hero"; // hero, flowchart, card-comparison, metric-highlight, code-snippet
    }

    public class ExplainerSceneDto
    {
        public string Id { get; set; } = string.Empty;
        public string Type { get; set; } = "hero";
        public string? Category { get; set; } = "tech";
        public string Title { get; set; } = string.Empty;
        public string? Subtitle { get; set; }
        public string Narration { get; set; } = string.Empty;
        public int DurationInFrames { get; set; } = 150;
        public string? VisualIcon { get; set; }
        public string? VisualTheme { get; set; }
        public string? ImageUrl { get; set; }
        public string? BgPrompt { get; set; }
        public string? BgStatus { get; set; } // "pending" | "generating" | "done" | "error"
        public List<string>? CharactersInScene { get; set; }
        public List<string>? EntityPrompts { get; set; }
        public List<SceneEntityDto>? Entities { get; set; }
        public string? Icon { get; set; }
        public List<string>? Tags { get; set; }
        public List<FlowchartNodeDto>? FlowchartNodes { get; set; }
        public List<CardComparisonItemDto>? ComparisonCards { get; set; }
        public MetricItemDto? Metric { get; set; }
        public CodeSnippetDto? CodeSnippet { get; set; }
        public List<string>? Takeaways { get; set; }
        public List<TimelineItemDto>? TimelineItems { get; set; }
        public List<BarChartItemDto>? BarItems { get; set; }
        public QuoteItemDto? Quote { get; set; }
    }

    public class FlowchartNodeDto
    {
        public string Id { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public string? Sublabel { get; set; }
        public string? Icon { get; set; }
        public string? Status { get; set; }
    }

    public class CardComparisonItemDto
    {
        public string Name { get; set; } = string.Empty;
        public string? Badge { get; set; }
        public string? Icon { get; set; }
        public List<string> Pros { get; set; } = new();
        public List<string>? Cons { get; set; } = new();
        public bool IsWinner { get; set; }
    }

    public class MetricItemDto
    {
        public string Value { get; set; } = string.Empty;
        public string? Prefix { get; set; }
        public string? Suffix { get; set; }
        public string Label { get; set; } = string.Empty;
        public string? Description { get; set; }
    }

    public class CodeSnippetDto
    {
        public string Language { get; set; } = "dockerfile";
        public string Code { get; set; } = string.Empty;
        public int? HighlightLine { get; set; }
    }

    public class TimelineItemDto
    {
        public string Label { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? Date { get; set; }
    }

    public class BarChartItemDto
    {
        public string Label { get; set; } = string.Empty;
        public double Value { get; set; }
        public string? Suffix { get; set; }
    }

    public class QuoteItemDto
    {
        public string Quote { get; set; } = string.Empty;
        public string? Author { get; set; }
        public string? Role { get; set; }
    }

    public class SceneEntityDto
    {
        public string Url { get; set; } = string.Empty;
        public string? Prompt { get; set; }
        public string? Status { get; set; } // "pending" | "generating" | "done" | "error"
        public string? Position { get; set; } = "right";
        public string? Animation { get; set; } = "pop";
        public double? Scale { get; set; } = 1.0;
    }

    public class ExplainerRegenerateImageRequest
    {
        [Required]
        public string Prompt { get; set; } = string.Empty;
        public string Kind { get; set; } = "bg"; // "bg" | "entity"
        public string AspectRatio { get; set; } = "16:9";
        public string? StylePackId { get; set; }
        public string? CharacterBible { get; set; }
        public List<Models.DTOs.Responses.CharacterProfileDto>? CharacterProfiles { get; set; }
        public long? Seed { get; set; }
    }
}

