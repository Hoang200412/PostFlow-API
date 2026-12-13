using System.Text.RegularExpressions;
using PostFlow.Models.DTOs.Requests;

namespace PostFlow.Services.Explainer
{
    public static class ExplainerSceneTypes
    {
        public const string Hero = "hero";
        public const string Flowchart = "flowchart";
        public const string CardComparison = "card-comparison";
        public const string MetricHighlight = "metric-highlight";
        public const string CodeSnippet = "code-snippet";
        public const string KeyTakeaway = "key-takeaway";
        public const string Timeline = "timeline";
        public const string BarChart = "bar-chart";
        public const string Quote = "quote";

        public static readonly IReadOnlySet<string> Known = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Hero, Flowchart, CardComparison, MetricHighlight, CodeSnippet, KeyTakeaway, Timeline, BarChart, Quote
        };
    }

    /// <summary>Chuẩn hóa loại scene và suy ra icon mặc định cho scene do AI hoặc người dùng cung cấp.</summary>
    public static class ExplainerSceneNormalizer
    {
        // Thứ tự quan trọng: quy tắc đứng trước thắng. Loại cụ thể phải đứng trước quy tắc chung ("chart" → flowchart).
        private static readonly (string SceneType, string[] Keywords)[] SceneTypeRules =
        {
            (ExplainerSceneTypes.BarChart, new[] { "barchart", "bargraph", "columnchart" }),
            (ExplainerSceneTypes.Timeline, new[] { "timeline", "chronology", "milestone" }),
            (ExplainerSceneTypes.Quote, new[] { "quote", "testimonial" }),
            (ExplainerSceneTypes.KeyTakeaway, new[] { "takeaway", "summary", "conclusion" }),
            (ExplainerSceneTypes.Flowchart, new[] { "flow", "chart", "arch", "diagram", "process", "pipeline", "workflow" }),
            (ExplainerSceneTypes.CardComparison, new[] { "compar", "card", "versus", "table" }),
            (ExplainerSceneTypes.MetricHighlight, new[] { "metric", "stat", "number", "highlight", "benchmark" }),
            (ExplainerSceneTypes.CodeSnippet, new[] { "code", "snippet", "terminal", "syntax", "script" }),
        };

        private static readonly (string Icon, string[] Keywords)[] FinanceIconRules =
        {
            ("dollar", new[] { "tiền", "thu nhập", "đô", "usd", "giàu" }),
            ("trending-up", new[] { "đầu tư", "tăng trưởng", "lợi nhuận", "lãi" }),
            ("wallet", new[] { "tiết kiệm", "chi phí", "ví", "ngân sách" }),
            ("barchart", new[] { "lạm phát", "thị trường", "thống kê", "chu kỳ" }),
            ("shield", new[] { "rủi ro", "bảo vệ", "an toàn", "bảo hiểm" }),
            ("target", new[] { "mục tiêu", "chiến lược" }),
            ("landmark", new[] { "ngân hàng", "thể chế" }),
        };

        private static readonly (string Icon, string[] Keywords)[] TechIconRules =
        {
            ("database", new[] { "database", "db", "lưu trữ", "sql" }),
            ("shield", new[] { "bảo mật", "security", "gateway", "shield", "auth" }),
            ("server", new[] { "server", "máy chủ", "backend" }),
            ("boxes", new[] { "cloud", "đám mây", "docker", "k8s", "container" }),
            ("zap", new[] { "tốc độ", "hiệu năng", "fast", "speed" }),
            ("network", new[] { "mạng", "network", "kết nối" }),
            ("terminal", new[] { "code", "lập trình", "terminal" }),
        };

        public static string NormalizeSceneType(string? rawType)
        {
            var lower = (rawType ?? string.Empty).Trim().ToLowerInvariant();
            if (ExplainerSceneTypes.Known.Contains(lower)) return lower;

            var compact = lower.Replace("-", string.Empty).Replace("_", string.Empty).Replace(" ", string.Empty);
            if (compact == "vs") return ExplainerSceneTypes.CardComparison;

            foreach (var (sceneType, keywords) in SceneTypeRules)
            {
                if (ContainsAny(compact, keywords)) return sceneType;
            }

            return ExplainerSceneTypes.Hero;
        }

        public static string DeduceVisualIcon(string sceneType, string? title, string? category)
        {
            var text = (title ?? string.Empty).ToLowerInvariant();

            if (ExplainerCategories.IsStory(category))
            {
                return sceneType switch
                {
                    ExplainerSceneTypes.Timeline => "activity",
                    ExplainerSceneTypes.Quote => "sparkles",
                    _ => "sparkles"
                };
            }

            if (ExplainerCategories.IsAds(category))
            {
                return FindIcon(FinanceIconRules, text) ?? sceneType switch
                {
                    ExplainerSceneTypes.Flowchart => "zap",
                    ExplainerSceneTypes.CardComparison => "layers",
                    ExplainerSceneTypes.MetricHighlight => "target",
                    _ => "sparkles"
                };
            }

            return FindIcon(TechIconRules, text) ?? sceneType switch
            {
                ExplainerSceneTypes.Flowchart => "network",
                ExplainerSceneTypes.CardComparison => "layers",
                ExplainerSceneTypes.MetricHighlight => "zap",
                ExplainerSceneTypes.CodeSnippet => "terminal",
                _ => "sparkles"
            };
        }

        /// <summary>
        /// Nếu AI trả về loại cảnh (flowchart, card-comparison, metric-highlight) nhưng thiếu dữ liệu con,
        /// tự động tổng hợp dữ liệu hợp lệ từ Title/Subtitle/Narration/Tags để giữ đa dạng bố cục video.
        /// </summary>
        public static int HydrateIncompleteScenes(IEnumerable<ExplainerSceneDto> scenes)
        {
            var hydrated = 0;
            foreach (var scene in scenes)
            {
                var normalizedType = NormalizeSceneType(scene.Type);
                scene.Type = normalizedType;

                if (!IsMissingRequiredData(scene)) continue;

                switch (normalizedType)
                {
                    case ExplainerSceneTypes.Flowchart:
                        scene.FlowchartNodes = BuildFallbackFlowchartNodes(scene);
                        hydrated++;
                        break;
                    case ExplainerSceneTypes.CardComparison:
                        scene.ComparisonCards = BuildFallbackComparisonCards(scene);
                        hydrated++;
                        break;
                    case ExplainerSceneTypes.MetricHighlight:
                        var metric = TryExtractMetricFromScene(scene);
                        if (metric != null)
                        {
                            scene.Metric = metric;
                            hydrated++;
                        }
                        break;
                }
            }
            return hydrated;
        }

        private static List<FlowchartNodeDto> BuildFallbackFlowchartNodes(ExplainerSceneDto scene)
        {
            var clauses = SplitClauses(scene.Narration);
            var step1 = clauses.ElementAtOrDefault(0) ?? TruncateWords(scene.Title, 5);
            var step2 = clauses.ElementAtOrDefault(1) ?? TruncateWords(scene.Subtitle ?? scene.Title, 5);
            var step3 = clauses.ElementAtOrDefault(2) ?? "Kết quả tối ưu";

            var defaultIcon = DeduceVisualIcon(ExplainerSceneTypes.Flowchart, scene.Title, scene.Category);
            return new List<FlowchartNodeDto>
            {
                new() { Id = "n1", Label = TruncateWords(step1, 5), Sublabel = "Bước 1", Icon = defaultIcon, Status = "normal" },
                new() { Id = "n2", Label = TruncateWords(step2, 5), Sublabel = "Bước 2", Icon = defaultIcon, Status = "active" },
                new() { Id = "n3", Label = TruncateWords(step3, 5), Sublabel = "Bước 3", Icon = defaultIcon, Status = "highlight" }
            };
        }

        private static List<CardComparisonItemDto> BuildFallbackComparisonCards(ExplainerSceneDto scene)
        {
            var leftName = scene.Tags?.ElementAtOrDefault(0) ?? "Cách truyền thống";
            var rightName = scene.Tags?.ElementAtOrDefault(1) ?? TruncateWords(scene.Title, 4);
            if (string.Equals(leftName, rightName, StringComparison.OrdinalIgnoreCase))
            {
                leftName = "Cách truyền thống";
            }

            var clauses = SplitClauses(scene.Narration);
            var proText = clauses.ElementAtOrDefault(1) ?? clauses.ElementAtOrDefault(0) ?? "Tối ưu hiệu năng & chi phí";
            var conText = clauses.ElementAtOrDefault(0) ?? "Tốn nhiều thời gian cấu hình";

            return new List<CardComparisonItemDto>
            {
                new()
                {
                    Name = leftName,
                    Badge = "Cũ",
                    Icon = "layers",
                    Pros = new List<string> { "Quen thuộc, dễ tiếp cận" },
                    Cons = new List<string> { TruncateWords(conText, 8) },
                    IsWinner = false
                },
                new()
                {
                    Name = rightName,
                    Badge = "Đề xuất",
                    Icon = "zap",
                    Pros = new List<string> { TruncateWords(proText, 8) },
                    Cons = new List<string>(),
                    IsWinner = true
                }
            };
        }

        private static MetricItemDto? TryExtractMetricFromScene(ExplainerSceneDto scene)
        {
            var source = $"{scene.Title} {scene.Narration}";
            var match = Regex.Match(source, @"(\d+(?:[.,]\d+)?)\s*(%|x|lần|giây|phút|giờ|ms|GB|TB|MB|đ|đồng|USD)?", RegexOptions.IgnoreCase);
            if (!match.Success) return null;

            return new MetricItemDto
            {
                Value = match.Groups[1].Value,
                Suffix = string.IsNullOrWhiteSpace(match.Groups[2].Value) ? null : match.Groups[2].Value,
                Label = TruncateWords(scene.Title, 6),
                Description = string.IsNullOrWhiteSpace(scene.Subtitle) ? TruncateWords(scene.Narration, 10) : scene.Subtitle
            };
        }

        private static List<string> SplitClauses(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return new List<string>();
            return Regex.Split(text, @"[.,;!?]+")
                .Select(s => s.Trim())
                .Where(s => s.Length >= 4)
                .ToList();
        }

        private static string TruncateWords(string? text, int maxWords)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            var words = text.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return words.Length <= maxWords ? string.Join(' ', words) : string.Join(' ', words.Take(maxWords));
        }

        /// <summary>
        /// Cảnh thiếu dữ liệu bắt buộc của loại cảnh (sơ đồ không đủ node, so sánh không đủ 2 thẻ, số liệu rỗng, code rỗng)
        /// sẽ render thành khung trống. Hạ những cảnh đó về "hero" (chỉ cần title/subtitle) và trả về số cảnh đã hạ.
        /// </summary>
        public static int DowngradeIncompleteScenes(IEnumerable<ExplainerSceneDto> scenes)
        {
            var downgraded = 0;
            foreach (var scene in scenes)
            {
                if (!IsMissingRequiredData(scene)) continue;
                scene.Type = ExplainerSceneTypes.Hero;
                downgraded++;
            }
            return downgraded;
        }

        private static bool IsMissingRequiredData(ExplainerSceneDto scene) => scene.Type switch
        {
            ExplainerSceneTypes.Flowchart => (scene.FlowchartNodes?.Count ?? 0) < 2,
            ExplainerSceneTypes.CardComparison => (scene.ComparisonCards?.Count ?? 0) < 2,
            ExplainerSceneTypes.MetricHighlight => string.IsNullOrWhiteSpace(scene.Metric?.Value),
            ExplainerSceneTypes.CodeSnippet => string.IsNullOrWhiteSpace(scene.CodeSnippet?.Code),
            ExplainerSceneTypes.BarChart => (scene.BarItems?.Count ?? 0) < 2,
            ExplainerSceneTypes.Timeline => (scene.TimelineItems?.Count ?? 0) < 2,
            ExplainerSceneTypes.KeyTakeaway => (scene.Takeaways?.Count ?? 0) < 2,
            ExplainerSceneTypes.Quote => string.IsNullOrWhiteSpace(scene.Quote?.Quote),
            _ => false
        };

        /// <summary>Icon mặc định khi scene chưa có icon.</summary>
        public static string DefaultIcon(string? category) =>
            ExplainerCategories.IsAds(category) ? "target" : "sparkles";

        /// <summary>Đảm bảo scene có Type chuẩn hóa, Category và VisualIcon hợp lệ.</summary>
        public static void ApplyDefaults(IEnumerable<ExplainerSceneDto> scenes, string? category)
        {
            var resolvedCategory = ExplainerCategories.Normalize(category);
            foreach (var scene in scenes)
            {
                scene.Type = (scene.Type ?? ExplainerSceneTypes.Hero).Trim().ToLowerInvariant();
                scene.Category = resolvedCategory;
                if (string.IsNullOrWhiteSpace(scene.VisualIcon))
                {
                    scene.VisualIcon = DefaultIcon(resolvedCategory);
                }
            }
        }

        private static string? FindIcon((string Icon, string[] Keywords)[] rules, string text)
        {
            foreach (var (icon, keywords) in rules)
            {
                if (ContainsAny(text, keywords)) return icon;
            }
            return null;
        }

        private static bool ContainsAny(string text, string[] keywords) =>
            keywords.Any(keyword => text.Contains(keyword, StringComparison.Ordinal));
    }
}
