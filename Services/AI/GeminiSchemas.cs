using System.Collections.Generic;
using PostFlow.Services.Explainer;

namespace PostFlow.Services.AI
{
    /// <summary>Schema đầu ra (responseSchema của Gemini) cho các lần sinh nội dung.</summary>
    public static class GeminiSchemas
    {
        private static Dictionary<string, object> Str(string? description = null, bool nullable = false)
        {
            var schema = new Dictionary<string, object> { ["type"] = "STRING" };
            if (description != null) schema["description"] = description;
            if (nullable) schema["nullable"] = true;
            return schema;
        }

        private static Dictionary<string, object> Int(string? description = null, bool nullable = false)
        {
            var schema = new Dictionary<string, object> { ["type"] = "INTEGER" };
            if (description != null) schema["description"] = description;
            if (nullable) schema["nullable"] = true;
            return schema;
        }

        private static Dictionary<string, object> Num(string? description = null) =>
            description == null
                ? new Dictionary<string, object> { ["type"] = "NUMBER" }
                : new Dictionary<string, object> { ["type"] = "NUMBER", ["description"] = description };

        private static Dictionary<string, object> Bool() => new() { ["type"] = "BOOLEAN" };

        private static Dictionary<string, object> StrEnum(params string[] values) =>
            new() { ["type"] = "STRING", ["format"] = "enum", ["enum"] = values };

        private static Dictionary<string, object> ArrayOf(object items, bool nullable = false, string? description = null)
        {
            var schema = new Dictionary<string, object> { ["type"] = "ARRAY", ["items"] = items };
            if (description != null) schema["description"] = description;
            if (nullable) schema["nullable"] = true;
            return schema;
        }

        private static Dictionary<string, object> Obj(
            Dictionary<string, object> properties, string[] required, bool nullable = false, string? description = null)
        {
            var schema = new Dictionary<string, object>
            {
                ["type"] = "OBJECT",
                ["properties"] = properties,
                ["required"] = required
            };
            if (description != null) schema["description"] = description;
            if (nullable) schema["nullable"] = true;
            return schema;
        }

        /// <summary>Schema kịch bản phân cảnh Explainer (storyboard).</summary>
        public static object Storyboard()
        {
            var flowchartNode = Obj(new()
            {
                ["id"] = Str(),
                ["label"] = Str(),
                ["sublabel"] = Str(nullable: true),
                ["icon"] = Str(nullable: true),
                ["status"] = StrEnum("normal", "active", "highlight")
            }, new[] { "id", "label" });

            var comparisonCard = Obj(new()
            {
                ["name"] = Str(),
                ["badge"] = Str(nullable: true),
                ["icon"] = Str(nullable: true),
                ["pros"] = ArrayOf(Str()),
                ["cons"] = ArrayOf(Str(), nullable: true),
                ["isWinner"] = Bool()
            }, new[] { "name", "pros", "isWinner" });

            var metric = Obj(new()
            {
                ["value"] = Str("Con số hiển thị, ví dụ 72 hoặc 3.5"),
                ["prefix"] = Str(nullable: true),
                ["suffix"] = Str(nullable: true),
                ["label"] = Str(),
                ["description"] = Str(nullable: true)
            }, new[] { "value", "label" }, nullable: true, description: "BẮT BUỘC điền đầy đủ khi type='metric-highlight'.");

            var codeSnippet = Obj(new()
            {
                ["language"] = Str(),
                ["code"] = Str(),
                ["highlightLine"] = Int("Số thứ tự dòng code cần làm nổi bật (1-based)", nullable: true)
            }, new[] { "language", "code" }, nullable: true, description: "BẮT BUỘC điền đầy đủ khi type='code-snippet'.");

            var timelineItem = Obj(new()
            {
                ["label"] = Str(),
                ["description"] = Str(nullable: true),
                ["date"] = Str(nullable: true)
            }, new[] { "label" });

            var barItem = Obj(new()
            {
                ["label"] = Str(),
                ["value"] = Num("Giá trị số của cột"),
                ["suffix"] = Str(nullable: true)
            }, new[] { "label", "value" });

            var quoteObj = Obj(new()
            {
                ["quote"] = Str(),
                ["author"] = Str(nullable: true),
                ["role"] = Str(nullable: true)
            }, new[] { "quote" }, nullable: true, description: "BẮT BUỘC điền khi type='quote'.");

            var scene = Obj(new()
            {
                ["id"] = Str(),
                ["type"] = StrEnum(
                    ExplainerSceneTypes.Hero,
                    ExplainerSceneTypes.Flowchart,
                    ExplainerSceneTypes.CardComparison,
                    ExplainerSceneTypes.MetricHighlight,
                    ExplainerSceneTypes.CodeSnippet,
                    ExplainerSceneTypes.BarChart,
                    ExplainerSceneTypes.Timeline,
                    ExplainerSceneTypes.KeyTakeaway,
                    ExplainerSceneTypes.Quote),
                ["visualIcon"] = Str(),
                ["tags"] = ArrayOf(Str(), nullable: true),
                ["title"] = Str(),
                ["subtitle"] = Str(nullable: true),
                ["narration"] = Str("Lời thoại tiếng Việt, đọc thành tiếng, không ký hiệu đặc biệt"),
                ["durationInFrames"] = Int("Số khung hình ở 30fps (ước lượng)"),
                ["bgPrompt"] = Str("Với story/ads: BẮT BUỘC 25-45 từ tiếng Anh mô tả trọn vẹn cả bối cảnh, hành động của nhân vật có mặt trong cảnh, ánh sáng và góc máy. Với tech: để null.", nullable: true),
                ["charactersInScene"] = ArrayOf(Str(), nullable: true, description: "Với story: danh sách id nhân vật (khớp với characterProfiles[].id) THỰC SỰ xuất hiện trong cảnh này; [] nếu cảnh thuần phong cảnh."),
                ["flowchartNodes"] = ArrayOf(flowchartNode, nullable: true, description: "BẮT BUỘC điền 3-4 node khi type='flowchart'."),
                ["comparisonCards"] = ArrayOf(comparisonCard, nullable: true, description: "BẮT BUỘC điền đúng 2 thẻ (1 thẻ isWinner=true) khi type='card-comparison'."),
                ["metric"] = metric,
                ["codeSnippet"] = codeSnippet,
                ["barItems"] = ArrayOf(barItem, nullable: true, description: "BẮT BUỘC điền 3-5 cột khi type='bar-chart'."),
                ["timelineItems"] = ArrayOf(timelineItem, nullable: true, description: "BẮT BUỘC điền 3-4 mốc khi type='timeline'."),
                ["takeaways"] = ArrayOf(Str(), nullable: true, description: "BẮT BUỘC điền 3-4 ý chính khi type='key-takeaway'."),
                ["quote"] = quoteObj
            }, new[] { "id", "type", "title", "narration", "durationInFrames", "bgPrompt" });

            var characterProfile = Obj(new()
            {
                ["id"] = Str("Mã ngắn không dấu của nhân vật (vd: tho, rua, co_be, soi)"),
                ["appearance"] = Str("Mô tả cố định 15-25 từ tiếng Anh về ngoại hình riêng của nhân vật này (loài/tuổi, gương mặt, màu mắt/lông/tóc, trang phục, phụ kiện)")
            }, new[] { "id", "appearance" });

            return Obj(new()
            {
                ["title"] = Str(),
                ["stylePackId"] = StrEnum("neon", "paper", "education", "newsroom", "lifestyle"),
                ["voiceId"] = Str(nullable: true),
                ["characterProfiles"] = ArrayOf(characterProfile, nullable: true, description: "Với story: hồ sơ ngoại hình cố định cho TỪNG nhân vật riêng biệt trong truyện. Với tech/ads: null hoặc []."),
                ["totalEstimatedSeconds"] = Int(),
                ["scenes"] = ArrayOf(scene)
            }, new[] { "title", "totalEstimatedSeconds", "scenes" });
        }

        /// <summary>Schema kết quả nghiên cứu chủ đề.</summary>
        public static object Research()
        {
            var chapter = Obj(new()
            {
                ["title"] = Str(),
                ["description"] = Str(),
                ["layoutType"] = StrEnum(
                    ExplainerSceneTypes.Hero,
                    ExplainerSceneTypes.Flowchart,
                    ExplainerSceneTypes.CardComparison,
                    ExplainerSceneTypes.MetricHighlight,
                    ExplainerSceneTypes.CodeSnippet,
                    ExplainerSceneTypes.BarChart,
                    ExplainerSceneTypes.Timeline,
                    ExplainerSceneTypes.KeyTakeaway,
                    ExplainerSceneTypes.Quote)
            }, new[] { "title", "description", "layoutType" });

            return Obj(new()
            {
                ["coreDefinition"] = Str(),
                ["keyFacts"] = ArrayOf(Str()),
                ["commonMisconceptions"] = ArrayOf(Str()),
                ["recommendedHooks"] = ArrayOf(Str()),
                ["suggestedChapters"] = ArrayOf(chapter)
            }, new[] { "coreDefinition", "keyFacts", "commonMisconceptions", "recommendedHooks", "suggestedChapters" });
        }

        /// <summary>Schema kịch bản video ngắn (hook, các cảnh, CTA).</summary>
        public static object Script()
        {
            var scene = Obj(new()
            {
                ["sceneNo"] = Int(),
                ["narration"] = Str("Lời thuyết minh tiếng Việt của cảnh"),
                ["visualDescription"] = Str("Mô tả hình ảnh trực quan bằng tiếng Việt"),
                ["visualKeyword"] = Str("Từ khóa tiếng Anh 2-4 từ để tìm stock footage"),
                ["duration"] = Int("Thời lượng cảnh tính bằng giây")
            }, new[] { "sceneNo", "narration", "visualDescription", "visualKeyword", "duration" });

            return Obj(new()
            {
                ["title"] = Str(),
                ["topic"] = Str(),
                ["hook"] = Str(),
                ["scenes"] = ArrayOf(scene),
                ["cta"] = Str()
            }, new[] { "title", "topic", "hook", "scenes", "cta" });
        }

        /// <summary>Schema bài viết mạng xã hội kèm tiêu đề và hashtag.</summary>
        public static object PostContent() => Obj(new()
        {
            ["title"] = Str("Tiêu đề ngắn gọn, thu hút bằng tiếng Việt"),
            ["content"] = Str("Nội dung bài viết mạng xã hội hoàn chỉnh bằng tiếng Việt (có mở đầu thu hút, thân bài rõ ràng và lời kêu gọi hành động tự nhiên)"),
            ["hashtags"] = ArrayOf(Str("Hashtag bắt đầu bằng dấu #"))
        }, new[] { "title", "content", "hashtags" });
    }
}
