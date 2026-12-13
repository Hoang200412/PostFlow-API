using System.Text;
using PostFlow.Models.DTOs.Requests;

namespace PostFlow.Services.Explainer
{
    /// <summary>Một yêu cầu gửi AI, tách vai trò/quy tắc cố định (System) khỏi dữ liệu của lần gọi (User).</summary>
    public sealed record ExplainerPrompt(string System, string User);

    /// <summary>Một phân cảnh trong kế hoạch gửi cho AI.</summary>
    public sealed record ScenePlan(int Index, string Type, string? ChapterTitle, string? ChapterDescription);

    /// <summary>Dựng prompt gửi AI cho bước nghiên cứu chủ đề và thiết kế storyboard.</summary>
    public static class ExplainerPromptBuilder
    {
        public const int MinScenes = 2;
        public const int MaxScenes = 16;

        private const string DefaultStoryboardDuration = "linh hoạt theo nội dung";
        private const int MaxFactLength = 400;
        private const int MaxListItems = 10;

        internal static bool IsStoryTopic(string? topic, string? category)
        {
            if (ExplainerCategories.IsStory(category)) return true;
            if (ExplainerCategories.IsAds(category)) return false;
            if (string.IsNullOrWhiteSpace(topic)) return false;
            var lower = topic.ToLowerInvariant();
            return lower.Contains("truyện") || lower.Contains("cổ tích") || lower.Contains("kể chuyện")
                || lower.Contains("ngụ ngôn") || lower.Contains("truyền thuyết") || lower.Contains("câu chuyện");
        }

        private static readonly string[] DefaultPlanTypes =
        {
            ExplainerSceneTypes.Hero,
            ExplainerSceneTypes.Flowchart,
            ExplainerSceneTypes.CardComparison,
            ExplainerSceneTypes.MetricHighlight
        };

        // Toàn bộ các loại cảnh Remotion render được.
        private static readonly HashSet<string> RenderableTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            ExplainerSceneTypes.Hero,
            ExplainerSceneTypes.Flowchart,
            ExplainerSceneTypes.CardComparison,
            ExplainerSceneTypes.MetricHighlight,
            ExplainerSceneTypes.CodeSnippet,
            ExplainerSceneTypes.BarChart,
            ExplainerSceneTypes.Timeline,
            ExplainerSceneTypes.KeyTakeaway,
            ExplainerSceneTypes.Quote
        };

        // ───────────────────────── Research ─────────────────────────

        public static ExplainerPrompt BuildResearchPrompt(
            ExplainerResearchRequest request, IReadOnlyList<string>? previousIssues = null)
        {
            var resolvedCategory = ExplainerCategories.Normalize(request.Category);
            var isStory = IsStoryTopic(request.Topic, resolvedCategory);
            if (isStory) resolvedCategory = ExplainerCategories.Story;
            var profile = CategoryProfile.For(resolvedCategory);

            var system = resolvedCategory switch
            {
                ExplainerCategories.Story => PromptSanitizer.JoinLines(new[]
                {
                    profile.ResearchRole,
                    "Nhiệm vụ: phân tích cốt truyện thuần túy để chuẩn bị dàn ý kể lại câu chuyện thành video lôi cuốn.",
                    "QUY TẮC:",
                    "- Giữ đúng chất văn học/dân gian của câu chuyện; KHÔNG biến thành bài phân tích học thuật, KHÔNG ví von sang công nghệ hay bảo mật.",
                    "- coreDefinition: tóm tắt ngắn gọn bối cảnh, nhân vật chính và thông điệp cốt lõi.",
                    "- keyFacts: 5-8 tình tiết/sự kiện quan trọng theo đúng trình tự thời gian (Mở đầu → Biến cố → Cao trào → Giải quyết → Kết thúc).",
                    "- commonMisconceptions: 1-2 bài học hoặc chi tiết ý nghĩa rút ra từ câu chuyện.",
                    "- recommendedHooks: 3 câu mở đầu gợi tò mò, dẫn thẳng vào không khí câu chuyện một cách tự nhiên.",
                    "- suggestedChapters: tự chọn số cảnh phù hợp để kể trọn vẹn câu chuyện (thường 5-10 cảnh). layoutType ưu tiên \"hero\" (hoặc \"timeline\", \"quote\").",
                    "- Viết toàn bộ bằng tiếng Việt tự nhiên, giàu hình ảnh.",
                    PromptSanitizer.DataBlockRule
                }),
                ExplainerCategories.Ads => PromptSanitizer.JoinLines(new[]
                {
                    profile.ResearchRole,
                    "Nhiệm vụ: phân tích sản phẩm/dịch vụ để xây dựng dàn ý video quảng cáo chuyển đổi cao (PAS/AIDA).",
                    "QUY TẮC:",
                    "- Chỉ dùng thông tin, tính năng, ưu đãi có thật từ chủ đề/sản phẩm người dùng cung cấp; KHÔNG tự bịa chứng nhận y tế, giải thưởng hay con số giảm giá ảo.",
                    "- coreDefinition: định vị ngắn gọn sản phẩm/dịch vụ này giải quyết vấn đề gì và dành cho ai.",
                    "- keyFacts: 4-6 điểm mạnh nổi bật (USP), lợi ích thực tế cho người dùng hoặc bằng chứng thuyết phục.",
                    "- commonMisconceptions: 2-3 nỗi đau/rào cản khiến khách hàng do dự kèm lời giải đáp thuyết phục.",
                    "- recommendedHooks: 3 câu mở đầu dạng scroll-stopper (3 giây đầu) đánh thẳng vào nỗi đau hoặc kết quả mơ ước của khách hàng.",
                    "- suggestedChapters: 4-6 chương theo mạch chuyển đổi: Hook 3s → Nỗi đau → Giải pháp & USP → So sánh/Bằng chứng → Kêu gọi hành động (CTA). layoutType thuộc: hero, card-comparison, metric-highlight, flowchart.",
                    "- Viết toàn bộ bằng tiếng Việt tự nhiên, đánh trúng tâm lý người mua.",
                    PromptSanitizer.DataBlockRule
                }),
                _ => PromptSanitizer.JoinLines(new[]
                {
                    profile.ResearchRole,
                    "Nhiệm vụ: nghiên cứu chuyên sâu chủ đề công nghệ để làm nền cho video giải thích ngắn gọn, sắc bén.",
                    "QUY TẮC:",
                    "- Chỉ nêu dữ kiện, kiến trúc, thông số bạn tin chắc là đúng và kiểm chứng được. Không bịa benchmark hay nguồn.",
                    "- Nếu không chắc con số chính xác, mô tả định tính hoặc thứ tự độ lớn.",
                    "- keyFacts: 4-6 dữ kiện kỹ thuật cụ thể, mỗi dữ kiện một câu độc lập, ưu tiên cơ chế hoạt động hoặc ví dụ thực tế.",
                    "- commonMisconceptions: 2-3 hiểu lầm kỹ thuật phổ biến kèm cách hiểu đúng ngắn gọn.",
                    "- recommendedHooks: 3 câu mở đầu sắc bén (gợi mở bất ngờ, câu hỏi khiêu khích, tuyên bố bằng dữ liệu), đọc trong ~3 giây.",
                    "- suggestedChapters: tự chọn số chương phù hợp với độ sâu chủ đề (thường 4-10 chương theo mạch: mở đầu → cơ chế/kiến trúc → code/so sánh → hiệu năng/lộ trình → kết luận). layoutType thuộc: hero, flowchart, card-comparison, metric-highlight, code-snippet, bar-chart, timeline, key-takeaway, quote.",
                    "- Viết toàn bộ bằng tiếng Việt tự nhiên, súc tích.",
                    PromptSanitizer.DataBlockRule
                })
            };

            var user = PromptSanitizer.JoinLines(new[]
            {
                PromptSanitizer.Wrap("Chủ đề", request.Topic, 300),
                PromptSanitizer.Wrap("Đối tượng khán giả", string.IsNullOrWhiteSpace(request.TargetAudience) ? profile.DefaultAudience : request.TargetAudience, 200),
                PromptSanitizer.Wrap("Văn phong", string.IsNullOrWhiteSpace(request.Tone) ? profile.DefaultTone : request.Tone, 200)
            });

            return new ExplainerPrompt(system, user + FormatIssues(previousIssues));
        }

        private static string FormatIssues(IReadOnlyList<string>? issues)
        {
            if (issues is not { Count: > 0 }) return string.Empty;

            var builder = new StringBuilder();
            builder.AppendLine().AppendLine().AppendLine("BẢN TRƯỚC CÓ LỖI, HÃY SỬA TẤT CẢ:");
            foreach (var issue in issues.Take(MaxListItems))
            {
                builder.AppendLine($"- {issue}");
            }
            return builder.ToString().TrimEnd();
        }

        // ───────────────────────── Storyboard ─────────────────────────

        /// <summary>Dựng prompt storyboard. <paramref name="previousIssues"/> là lỗi của bản trước (nếu đang sinh lại).</summary>
        public static ExplainerPrompt BuildStoryboardPrompt(
            ExplainerRenderRequest request, IReadOnlyList<string>? previousIssues = null)
        {
            var resolvedCategory = ExplainerCategories.Normalize(request.Category);
            var isStory = IsStoryTopic(request.Topic, resolvedCategory);
            if (isStory) resolvedCategory = ExplainerCategories.Story;
            var isAds = ExplainerCategories.IsAds(resolvedCategory);
            var profile = CategoryProfile.For(resolvedCategory);
            var plan = PlanScenes(request, profile);
            var hasExplicitDuration = !string.IsNullOrWhiteSpace(request.TargetDuration);
            var range = NarrationHelper.ParseTarget(hasExplicitDuration ? request.TargetDuration! : (isAds ? "30-45 giây" : "60-90 giây"));

            return new ExplainerPrompt(
                BuildStoryboardSystem(profile, resolvedCategory),
                BuildStoryboardUser(request, profile, plan, range, hasExplicitDuration, resolvedCategory, previousIssues));
        }

        /// <summary>Lập kế hoạch số cảnh và loại cảnh: bám dàn ý chương của bước nghiên cứu, nếu thiếu thì dùng kế hoạch mặc định.</summary>
        public static IReadOnlyList<ScenePlan> PlanScenes(ExplainerRenderRequest request) =>
            PlanScenes(request, CategoryProfile.For(request.Category));

        private static IReadOnlyList<ScenePlan> PlanScenes(ExplainerRenderRequest request, CategoryProfile profile)
        {
            var chapters = (request.ResearchDossier?.Chapters ?? new List<ExplainerChapterDto>())
                .Where(chapter => !string.IsNullOrWhiteSpace(chapter.Title))
                .Take(MaxScenes)
                .ToList();

            var plan = new List<(string Type, string? Title, string? Description)>();
            foreach (var chapter in chapters)
            {
                plan.Add((ResolveRenderableType(chapter.LayoutType, profile), chapter.Title, chapter.Description));
            }

            // Thiếu cảnh so với mức tối thiểu: bổ sung các loại cảnh mặc định chưa dùng.
            foreach (var type in DefaultPlanTypes)
            {
                if (plan.Count >= MinScenes) break;
                if (plan.All(item => item.Type != type)) plan.Add((type, null, null));
            }

            // Không có dàn ý nào: dùng đủ kế hoạch mặc định.
            if (chapters.Count == 0)
            {
                plan.Clear();
                plan.AddRange(DefaultPlanTypes.Select(type => (type, (string?)null, (string?)null)));
            }

            return plan
                .Select((item, index) => new ScenePlan(index + 1, item.Type, item.Title, item.Description))
                .ToList();
        }

        private static string ResolveRenderableType(string? rawType, CategoryProfile profile)
        {
            var type = ExplainerSceneNormalizer.NormalizeSceneType(rawType);

            if (!RenderableTypes.Contains(type))
            {
                type = type switch
                {
                    ExplainerSceneTypes.Timeline or ExplainerSceneTypes.BarChart => ExplainerSceneTypes.Flowchart,
                    _ => ExplainerSceneTypes.Hero
                };
            }

            if (type == ExplainerSceneTypes.CodeSnippet && !profile.AllowsCode)
            {
                type = ExplainerSceneTypes.Flowchart;
            }

            return type;
        }

        private static string BuildStoryboardSystem(CategoryProfile profile, string resolvedCategory)
        {
            var isStory = ExplainerCategories.IsStory(resolvedCategory);
            var isAds = ExplainerCategories.IsAds(resolvedCategory);

            var builder = new StringBuilder();
            builder.AppendLine(profile.DirectorRole);
            builder.AppendLine(isStory
                ? "Nhiệm vụ: kể lại câu chuyện một cách trọn vẹn, cuốn hút, mạch lạc từ mở đầu, diễn biến, cao trào đến kết thúc."
                : isAds
                    ? "Nhiệm vụ: thiết kế kịch bản video quảng cáo ngắn chuyển đổi cao theo mạch Hook → Nỗi đau → Giải pháp → Bằng chứng → CTA."
                    : "Nhiệm vụ: thiết kế kịch bản phân cảnh công nghệ phong cách Motion Graphics hiện đại, mạch lạc từ mở đầu tới kết luận.");
            builder.AppendLine();
            builder.AppendLine("QUY TẮC NỘI DUNG:");
            if (isStory)
            {
                builder.AppendLine("- Kể lại ĐÚNG cốt truyện từ mở đầu đến kết thúc bằng giọng kể truyền cảm, dễ nghe; KHÔNG biến thành bài phân tích học thuật hay ví von công nghệ.");
                builder.AppendLine("- Mỗi cảnh là một phân đoạn rõ ràng của câu chuyện; lời thoại (narration) nối tiếp nhau tự nhiên như đang đọc truyện.");
                builder.AppendLine("- Dùng type \"hero\" cho các phân đoạn truyện (kèm title ngắn, subtitle tóm tắt và bgPrompt vẽ trọn vẹn cả nhân vật lẫn bối cảnh).");
                builder.AppendLine("- stylePackId ưu tiên \"paper\" hoặc \"lifestyle\".");
            }
            else if (isAds)
            {
                builder.AppendLine("- Cảnh đầu tiên (3 giây đầu) phải đánh trúng nỗi đau hoặc lợi ích lớn nhất để giữ chân người xem.");
                builder.AppendLine("- Làm nổi bật USP sản phẩm/dịch vụ, có thể dùng \"card-comparison\" (Trước vs Sau) hoặc \"metric-highlight\" (lợi ích nổi bật), không bịa số liệu ảo.");
                builder.AppendLine("- Cảnh cuối BẮT BUỘC có lời kêu gọi hành động (CTA) rõ ràng (đặt mua, dùng thử, inbox, tải app...).");
                builder.AppendLine("- bgPrompt mô tả bối cảnh thương mại/đời sống sạch sẽ không chữ; entityPrompts mô tả sản phẩm hoặc nhân vật trải nghiệm để tách nền.");
                builder.AppendLine("- stylePackId ưu tiên \"lifestyle\" hoặc \"neon\".");
            }
            else
            {
                builder.AppendLine("- Khi có phần \"Dữ liệu nghiên cứu\", đó là nguồn sự thật DUY NHẤT: mọi con số, tên riêng, khẳng định phải lấy từ đó. Không tự thêm số liệu ngoài danh sách.");
                builder.AppendLine("- Khi không có dữ liệu nghiên cứu, chỉ dùng số liệu bạn chắc chắn đúng; nếu không chắc thì mô tả định tính.");
                builder.AppendLine("- Cảnh đầu tiên mở bằng đúng ý của hook đã cho (có thể diễn đạt lại cho mượt khi đọc thành tiếng).");
                builder.AppendLine("- Mỗi cảnh một ý chính; narration các cảnh nối liền mạch, cảnh sau tiếp nối cảnh trước, không lặp ý.");
                builder.AppendLine("- Nếu có hiểu lầm cần đính chính, một cảnh phải nêu rõ hiểu lầm đó và cách hiểu đúng.");
                builder.AppendLine("- Cảnh cuối chốt thông điệp cần nhớ (ưu tiên dùng type \"key-takeaway\" với 3-4 ý súc tích) và có lời kêu gọi hành động ngắn.");
                builder.AppendLine("- QUAN TRỌNG VỀ ĐA DẠNG CẢNH TECH: Chỉ dùng \"hero\" cho cảnh mở đầu (s1). Các cảnh thân bài BẮT BUỘC luân phiên dùng \"flowchart\", \"code-snippet\", \"card-comparison\", \"bar-chart\", \"timeline\", \"metric-highlight\" — KHÔNG lặp 2 cảnh liên tiếp cùng type.");
                builder.AppendLine("- Mỗi cảnh viết narration sâu sắc, giải thích rõ cơ chế hoặc ví dụ thực tế (khoảng 30-45 từ/cảnh), KHÔNG viết 1 câu cụt lủn.");
                builder.AppendLine("- stylePackId ưu tiên \"neon\" hoặc \"newsroom\".");
            }
            builder.AppendLine("- Mọi văn bản (title, subtitle, narration, nhãn) viết tiếng Việt CÓ DẤU đầy đủ; tuyệt đối không viết không dấu.");
            builder.AppendLine("- narration là tiếng Việt tự nhiên để đọc thành tiếng: câu ngắn, không emoji, không ký hiệu đặc biệt, không viết tắt khó đọc.");
            builder.AppendLine("- Số lượng từ narration phải khớp tổng số từ mục tiêu được nêu ở phần yêu cầu.");
            builder.AppendLine("- Tuyệt đối không để khung hình trống hay chỉ có chữ thô: mỗi cảnh có visualIcon hợp lệ, tags gồm 2 từ khóa nổi bật của chủ đề, và cấu trúc dữ liệu đúng loại cảnh.");
            if (!profile.AllowsCode)
            {
                builder.AppendLine("- Lĩnh vực này KHÔNG dùng loại cảnh \"code-snippet\". Dùng \"flowchart\", \"card-comparison\", \"metric-highlight\" hoặc \"hero\".");
            }
            builder.AppendLine();
            builder.AppendLine($"Danh sách visualIcon hợp lệ: {profile.AllowedIcons}.");
            builder.AppendLine();
            builder.AppendLine("CÁC LOẠI CẢNH (type viết thường — hãy ĐA DẠNG HÓA, tránh lặp 2 cảnh liên tiếp cùng type):");
            builder.AppendLine("1. \"hero\": mở đầu hoặc kết luận, biểu tượng trung tâm lớn, title, subtitle và tags.");
            builder.AppendLine("2. \"flowchart\": sơ đồ luồng/chu trình 3-4 node (flowchartNodes), mỗi node có label, sublabel, icon.");
            builder.AppendLine("3. \"card-comparison\": so sánh 2 bên (comparisonCards) có badge, icon, pros, cons; đúng một bên isWinner = true.");
            builder.AppendLine("4. \"metric-highlight\": một con số đột phá (metric.value, label, description) kèm đồng hồ đo.");
            builder.AppendLine("5. \"code-snippet\": cửa sổ Terminal/IDE (codeSnippet.language, code, highlightLine) — rất nên dùng cho chủ đề Công nghệ.");
            builder.AppendLine("6. \"bar-chart\": biểu đồ cột so sánh 3-5 đối tượng/benchmark (barItems: label, value, suffix).");
            builder.AppendLine("7. \"timeline\": dòng thời gian / lộ trình 3-4 mốc (timelineItems: label, description, date).");
            builder.AppendLine("8. \"key-takeaway\": tổng kết 3-4 điểm cốt lõi cần nhớ (takeaways: string[]).");
            builder.AppendLine("9. \"quote\": câu nói/nguyên lý kinh điển (quote: quote, author, role).");
            builder.AppendLine("Trường durationInFrames chỉ là ước lượng ở 30fps; thời lượng thật sẽ được tính theo giọng đọc.");
            builder.AppendLine();
            builder.AppendLine("VÍ DỤ ĐỊNH DẠNG (chỉ minh hoạ cấu trúc dữ liệu, KHÔNG sao chép nội dung, tiêu đề hay con số):");
            builder.AppendLine(HeroExample(profile, isStory || isAds));
            if (isAds)
            {
                builder.AppendLine(profile.FlowchartScene);
                builder.AppendLine(profile.ComparisonScene);
                builder.AppendLine(profile.MetricScene);
            }
            else if (!isStory)
            {
                builder.AppendLine(profile.FlowchartScene);
                builder.AppendLine(profile.ComparisonScene);
                builder.AppendLine(profile.MetricScene);
                builder.AppendLine(StoryboardTemplates.TechCodeSnippet);
                builder.AppendLine(StoryboardTemplates.TechBarChart);
                builder.AppendLine(StoryboardTemplates.TechKeyTakeaway);
            }
            builder.AppendLine();
            builder.AppendLine("SINH PROMPT ẢNH & CHẤT RIÊNG CHO VIDEO:");
            builder.AppendLine("- stylePackId: chọn 1 gói phong cách hợp với chủ đề nhất trong: \"neon\", \"paper\", \"education\", \"newsroom\", \"lifestyle\".");
            builder.AppendLine("- voiceId: chọn giọng đọc phù hợp trong: \"diem_trinh\", \"hung_thinh\", \"mai_linh\", \"tuan_ngoc\", \"ngoc_huyen\", \"duc_duy\".");
            if (isStory || isAds)
            {
                if (isStory)
                {
                    builder.AppendLine("- characterProfiles (BẮT BUỘC cho story): tạo mảng hồ sơ ngoại hình CỐ ĐỊNH cho TỪNG nhân vật riêng biệt trong truyện: { \"id\": \"ma_ngan\", \"appearance\": \"15-25 từ tiếng Anh mô tả ngoại hình riêng (loài/tuổi, mặt, tóc/tai, trang phục, phụ kiện)\" }.");
                    builder.AppendLine("  + Ví dụ: [{\"id\":\"tho\",\"appearance\":\"A smug white anthropomorphic rabbit with tall ears, wearing a blue racing vest and red headband\"}, {\"id\":\"rua\",\"appearance\":\"A determined small green tortoise with a mossy brown shell, round glasses, tiny yellow scarf\"}].");
                    builder.AppendLine("- charactersInScene (BẮT BUỘC cho từng cảnh của story): chỉ liệt kê đúng id những nhân vật THỰC SỰ xuất hiện trong cảnh đó (vd [\"tho\"] nếu cảnh chỉ có Thỏ ngủ; [\"rua\"] nếu chỉ có Rùa bò; [\"tho\",\"rua\"] nếu cả 2 gặp nhau; [] nếu cảnh thuần phong cảnh). KHÔNG nhét đủ tất cả nhân vật vào mọi cảnh!");
                }
                builder.AppendLine("- bgPrompt (BẮT BUỘC cho MỌI cảnh): viết 25-45 từ tiếng Anh mô tả TRỌN VẸN bức ảnh minh họa của cảnh đó (chỉ mô tả đúng nhân vật có mặt trong charactersInScene cùng bối cảnh) theo đủ 4 yếu tố:");
                builder.AppendLine("  1) Nhân vật / chủ thể chính & hành động cụ thể trong cảnh (ghi rõ ngoại hình, trang phục, biểu cảm, tư thế; GIỮ NGUYÊN mô tả ngoại hình cốt lõi của nhân vật xuyên suốt các cảnh để đồng nhất hình ảnh).");
                builder.AppendLine("  2) Địa điểm, bối cảnh & chi tiết môi trường xung quanh khớp với lời thoại.");
                builder.AppendLine("  3) Ánh sáng, không khí, bảng màu và phong cách minh họa đồng nhất toàn truyện.");
                builder.AppendLine("  4) Đa dạng góc quay giữa các cảnh để chuyển cảnh tự nhiên (luân phiên wide establishing shot, medium shot, close-up emotional shot, over-the-shoulder view; NO text, NO letters, NO watermark).");
                if (isStory)
                {
                    builder.AppendLine("  + Ví dụ mẫu (Kể chuyện): bgPrompt = \"Whimsical storybook illustration of a cute little girl wearing a bright red hooded cloak and blue dress, carrying a woven wicker basket, walking cheerfully along a sunlit enchanted pine forest path with wildflowers, warm golden hour sunbeams, medium wide shot, no text, no watermark\".");
                }
                else
                {
                    builder.AppendLine("  + Ví dụ mẫu (Quảng cáo): bgPrompt = \"Clean lifestyle photography of sleek matte black wireless over-ear headphones resting on a modern minimalist wooden office desk beside a laptop near a sunny window, soft blurred city skyline, warm morning light, medium close-up, no text\".");
                }
            }
            else
            {
                builder.AppendLine("- QUAN TRỌNG VỚI CHỦ ĐỀ CÔNG NGHỆ: Đặt bgPrompt = null (KHÔNG tạo ảnh bằng AI vì toàn bộ video Tech dùng nền đồ họa code sắc nét của Remotion).");
                builder.AppendLine("- Thay vào đó, hãy làm giàu dữ liệu cấu trúc cho từng cảnh (flowchartNodes, comparisonCards, barItems, timelineItems, metric, codeSnippet kèm highlightLine, takeaways) và kết hợp nhiều loại cảnh khác nhau.");
            }
            builder.AppendLine("- Số lượng cảnh linh hoạt (từ 2 đến 16 cảnh) miễn khớp mạch kể và độ phức tạp chủ đề.");
            builder.AppendLine();
            builder.AppendLine("Đầu ra là JSON thuần: { \"title\", \"stylePackId\", \"voiceId\", \"characterProfiles\", \"totalEstimatedSeconds\", \"scenes\": [...] }.");
            builder.Append(PromptSanitizer.DataBlockRule);
            return builder.ToString();
        }

        /// <summary>Trường dữ liệu bắt buộc của từng loại cảnh; nêu ngay ở từng dòng kế hoạch để model không bỏ sót.</summary>
        internal static string TypeRequirement(string type) => type switch
        {
            ExplainerSceneTypes.Flowchart => "BẮT BUỘC có flowchartNodes gồm 3-4 node (id, label, sublabel, icon, status)",
            ExplainerSceneTypes.CardComparison => "BẮT BUỘC có comparisonCards gồm đúng 2 thẻ (name, badge, icon, pros, cons), đúng một thẻ isWinner = true",
            ExplainerSceneTypes.MetricHighlight => "BẮT BUỘC có metric (value, label, description); value là con số lấy từ dữ kiện nghiên cứu",
            ExplainerSceneTypes.CodeSnippet => "BẮT BUỘC có codeSnippet (language, code, highlightLine)",
            ExplainerSceneTypes.BarChart => "BẮT BUỘC có barItems gồm 3-5 cột (label, value, suffix)",
            ExplainerSceneTypes.Timeline => "BẮT BUỘC có timelineItems gồm 3-4 mốc (label, description, date)",
            ExplainerSceneTypes.KeyTakeaway => "BẮT BUỘC có takeaways gồm 3-4 ý chính (string[])",
            ExplainerSceneTypes.Quote => "BẮT BUỘC có quote (quote, author, role)",
            _ => "có title, subtitle và tags gồm 2 từ khoá"
        };

        private static string HeroExample(CategoryProfile profile, bool includeImagePrompts) =>
            includeImagePrompts
                ? "{ \"id\": \"s1\", \"type\": \"hero\", \"visualIcon\": \"" + profile.HeroIcon + "\", \"tags\": " + profile.DefaultTags
                  + ", \"title\": \"Tiêu đề cảnh\", \"subtitle\": \"Mô tả ngắn\", \"narration\": \"Lời thoại tiếng Việt\", \"durationInFrames\": 120"
                  + ", \"bgPrompt\": \"Whimsical storybook illustration of a cute little girl in a bright red hooded cloak carrying a wicker basket along a sunlit enchanted forest path with wildflowers, warm golden hour light, wide shot, no text\" }"
                : "{ \"id\": \"s1\", \"type\": \"hero\", \"visualIcon\": \"" + profile.HeroIcon + "\", \"tags\": " + profile.DefaultTags
                  + ", \"title\": \"Tiêu đề cảnh\", \"subtitle\": \"Mô tả ngắn\", \"narration\": \"Lời thoại\", \"durationInFrames\": 120, \"bgPrompt\": null }";

        private static string BuildStoryboardUser(
            ExplainerRenderRequest request,
            CategoryProfile profile,
            IReadOnlyList<ScenePlan> plan,
            DurationRange range,
            bool hasExplicitDuration,
            string resolvedCategory,
            IReadOnlyList<string>? previousIssues)
        {
            var dossier = request.ResearchDossier;
            var totalWords = NarrationHelper.TargetWords(range);
            var wordsPerScene = Math.Max(15, totalWords / Math.Max(1, plan.Count));

            var builder = new StringBuilder();
            builder.AppendLine(PromptSanitizer.Wrap("Chủ đề", request.Topic, 300));
            builder.AppendLine($"Lĩnh vực: {resolvedCategory}");
            var title = PromptSanitizer.Wrap("Tiêu đề video mong muốn", request.Title, 200);
            if (title.Length > 0) builder.AppendLine(title);
            builder.AppendLine($"Tỷ lệ khung hình: {request.AspectRatio}");
            builder.AppendLine(hasExplicitDuration
                ? $"Thời lượng mục tiêu: {request.TargetDuration} → tổng lời thoại khoảng {totalWords} từ (mỗi cảnh khoảng {wordsPerScene} từ)."
                : $"Thời lượng: {DefaultStoryboardDuration} — tự chủ động độ dài phù hợp để kể trọn vẹn nội dung (không cần gò bó quá ngắn; mỗi cảnh khoảng 25-45 từ tự nhiên).");

            var hook = PromptSanitizer.Wrap("Hook mở đầu đã chọn", request.SelectedHook, 300);
            if (hook.Length > 0) builder.AppendLine(hook);

            if (dossier != null)
            {
                AppendDossier(builder, dossier);
            }

            builder.AppendLine();
            builder.AppendLine($"GỢI Ý DÀN Ý PHÂN CẢNH (tham khảo {plan.Count} mục sau; bạn có thể giữ, gộp hoặc mở rộng từ {MinScenes} đến {MaxScenes} cảnh sao cho phù hợp nhất với chủ đề):");
            foreach (var scene in plan)
            {
                var chapter = string.IsNullOrWhiteSpace(scene.ChapterTitle)
                    ? string.Empty
                    : $" | chương: {PromptSanitizer.Clean(scene.ChapterTitle, 150)}"
                      + (string.IsNullOrWhiteSpace(scene.ChapterDescription)
                          ? string.Empty
                          : $" — {PromptSanitizer.Clean(scene.ChapterDescription, 250)}");
                builder.AppendLine($"Cảnh {scene.Index} (id \"s{scene.Index}\") | type: \"{scene.Type}\"{chapter} | khoảng {wordsPerScene} từ | {TypeRequirement(scene.Type)}");
            }

            return builder.ToString().TrimEnd() + FormatIssues(previousIssues);
        }

        private static void AppendDossier(StringBuilder builder, ExplainerResearchDossierDto dossier)
        {
            builder.AppendLine();
            builder.AppendLine("DỮ LIỆU NGHIÊN CỨU (nguồn sự thật duy nhất):");

            var definition = PromptSanitizer.Wrap("Định nghĩa cốt lõi", dossier.CoreDefinition, 500);
            if (definition.Length > 0) builder.AppendLine(definition);

            AppendList(builder, "Dữ kiện (phải dùng làm nội dung và số liệu cho các cảnh)", dossier.KeyFacts);
            AppendList(builder, "Hiểu lầm cần đính chính", dossier.CommonMisconceptions);
        }

        private static void AppendList(StringBuilder builder, string heading, IEnumerable<string>? items)
        {
            var cleaned = (items ?? Enumerable.Empty<string>())
                .Select(item => PromptSanitizer.Clean(item, MaxFactLength))
                .Where(item => item.Length > 0)
                .Take(MaxListItems)
                .ToList();
            if (cleaned.Count == 0) return;

            builder.AppendLine($"{heading}:");
            for (var i = 0; i < cleaned.Count; i++)
            {
                builder.AppendLine($"  {i + 1}. <du_lieu>{cleaned[i]}</du_lieu>");
            }
        }

        // ───────────────────────── Hồ sơ theo lĩnh vực ─────────────────────────

        /// <summary>Cấu hình prompt theo lĩnh vực. "general" dùng bộ icon và scene mẫu của "tech" (Tech phải khai báo trước General).</summary>
        private sealed record CategoryProfile(
            bool AllowsCode,
            string ResearchRole,
            string DirectorRole,
            string DefaultAudience,
            string DefaultTone,
            string AllowedIcons,
            string HeroIcon,
            string DefaultTags,
            string FlowchartScene,
            string ComparisonScene,
            string MetricScene)
        {
            private static readonly CategoryProfile Tech = new(
                AllowsCode: true,
                ResearchRole: "Bạn là Giám đốc Nghiên cứu Nội dung Giáo dục & Giải thích Công nghệ hàng đầu thế giới (Phong cách 3Blue1Brown, Fireship).",
                DirectorRole: "Bạn là Giám đốc Sáng tạo & Đồ họa Chuyển động (Creative Visual Director Agent) hàng đầu thế giới cho video giải thích công nghệ Remotion (Phong cách 3Blue1Brown, Fireship, Kurzgesagt).",
                DefaultAudience: "Lập trình viên / Người yêu công nghệ",
                DefaultTone: "Cuốn hút, súc tích, thực tế",
                AllowedIcons: "\"server\", \"database\", \"cloud\", \"cpu\", \"boxes\", \"shield\", \"terminal\", \"network\", \"laptop\", \"zap\", \"sparkles\", \"activity\", \"layers\"",
                HeroIcon: "sparkles",
                DefaultTags: "[\"KIẾN TRÚC HIỆN ĐẠI\", \"TỐI ƯU HIỆU NĂNG\"]",
                FlowchartScene: StoryboardTemplates.TechFlowchart,
                ComparisonScene: StoryboardTemplates.TechComparison,
                MetricScene: StoryboardTemplates.TechMetric);

            private static readonly CategoryProfile Story = new(
                AllowsCode: false,
                ResearchRole: "Bạn là Biên kịch Kể chuyện Giàu Cảm Xúc & Hình Ảnh (Storyteller Scriptwriter).",
                DirectorRole: "Bạn là Đạo diễn Hoạt hình Kể chuyện (Storyteller Visual Director) cho video Remotion giàu cảm xúc, mạch lạc từ mở đầu đến kết thúc.",
                DefaultAudience: "Mọi lứa tuổi / Người thích nghe kể chuyện",
                DefaultTone: "Truyền cảm, lôi cuốn, giàu hình ảnh",
                AllowedIcons: "\"sparkles\", \"shield\", \"activity\", \"layers\", \"target\", \"zap\"",
                HeroIcon: "sparkles",
                DefaultTags: "[\"KỂ CHUYỆN\", \"CẢM XÚC\"]",
                FlowchartScene: StoryboardTemplates.TechFlowchart,
                ComparisonScene: StoryboardTemplates.TechComparison,
                MetricScene: StoryboardTemplates.TechMetric);

            private static readonly CategoryProfile Ads = new(
                AllowsCode: false,
                ResearchRole: "Bạn là Chiến lược gia Nội dung Quảng cáo & Chuyển đổi Cao (Performance Creative Strategist - PAS/AIDA).",
                DirectorRole: "Bạn là Giám đốc Sáng tạo Video Quảng cáo (Ad Creative Director) cho video ngắn Remotion đánh trúng nhu cầu khách hàng và kêu gọi hành động rõ ràng.",
                DefaultAudience: "Khách hàng mục tiêu / Người tiêu dùng",
                DefaultTone: "Thuyết phục, súc tích, đánh trúng nhu cầu, CTA rõ",
                AllowedIcons: "\"target\", \"sparkles\", \"zap\", \"shield\", \"layers\", \"activity\", \"trending-up\"",
                HeroIcon: "target",
                DefaultTags: "[\"GIẢI PHÁP TỐI ƯU\", \"ƯU ĐÃI NỔI BẬT\"]",
                FlowchartScene: StoryboardTemplates.AdsFlowchart,
                ComparisonScene: StoryboardTemplates.AdsComparison,
                MetricScene: StoryboardTemplates.AdsMetric);

            public static CategoryProfile For(string? category)
            {
                if (ExplainerCategories.IsStory(category)) return Story;
                if (ExplainerCategories.IsAds(category)) return Ads;
                return Tech;
            }
        }
    }
}
