namespace PostFlow.Services.Explainer
{
    /// <summary>Scene mẫu (JSON) chèn vào prompt storyboard để AI bám đúng cấu trúc dữ liệu.</summary>
    internal static class StoryboardTemplates
    {
        public const string TechFlowchart = """
            {
              "id": "s2",
              "type": "flowchart",
              "visualIcon": "network",
              "title": "Cơ Chế Hoạt Động Cốt Lõi",
              "subtitle": "Quy trình xử lý dữ liệu tự động",
              "narration": "Lời thoại giải thích luồng hoạt động từng bước",
              "durationInFrames": 150,
              "flowchartNodes": [
                { "id": "1", "label": "Client", "sublabel": "Gửi request", "icon": "laptop", "status": "normal" },
                { "id": "2", "label": "API Gateway", "sublabel": "Bảo mật & Điều phối", "icon": "shield", "status": "active" },
                { "id": "3", "label": "Core Engine", "sublabel": "Xử lý siêu tốc", "icon": "cpu", "status": "highlight" },
                { "id": "4", "label": "Database", "sublabel": "Lưu trữ an toàn", "icon": "database", "status": "normal" }
              ]
            }
            """;

        public const string AdsFlowchart = """
            {
              "id": "s2",
              "type": "flowchart",
              "visualIcon": "sparkles",
              "title": "Hành Trình Trải Nghiệm Sản Phẩm",
              "subtitle": "3 bước giải quyết vấn đề tức thì",
              "narration": "Lời thoại giới thiệu cách sản phẩm giải quyết nỗi đau khách hàng nhanh chóng",
              "durationInFrames": 150,
              "flowchartNodes": [
                { "id": "1", "label": "Vấn Đề", "sublabel": "Nỗi đau hiện tại", "icon": "target", "status": "normal" },
                { "id": "2", "label": "Giải Pháp", "sublabel": "Sử dụng sản phẩm", "icon": "sparkles", "status": "highlight" },
                { "id": "3", "label": "Kết Quả", "sublabel": "Hiệu quả vượt trội", "icon": "zap", "status": "active" }
              ]
            }
            """;

        public const string TechComparison = """
            {
              "id": "s3",
              "type": "card-comparison",
              "visualIcon": "layers",
              "title": "So Sánh Hiệu Năng",
              "subtitle": "Sự khác biệt vượt trội",
              "narration": "Lời thoại đối chiếu giữa phương pháp cũ và kiến trúc mới",
              "durationInFrames": 150,
              "comparisonCards": [
                {
                  "name": "Giải Pháp Cũ",
                  "badge": "Truyền Thống",
                  "icon": "server",
                  "pros": ["Dễ bắt đầu"],
                  "cons": ["Độ trễ cao", "Tốn tài nguyên"],
                  "isWinner": false
                },
                {
                  "name": "Giải Pháp Mới",
                  "badge": "Đột Phá",
                  "icon": "zap",
                  "pros": ["Nhanh gấp 10 lần", "Tự động mở rộng", "Tiết kiệm 80% chi phí"],
                  "cons": [],
                  "isWinner": true
                }
              ]
            }
            """;

        public const string AdsComparison = """
            {
              "id": "s3",
              "type": "card-comparison",
              "visualIcon": "layers",
              "title": "Trước & Sau Khi Sử Dụng",
              "subtitle": "Khác biệt rõ rệt ngay từ lần đầu",
              "narration": "Lời thoại so sánh giải pháp cũ tốn kém với sản phẩm nổi bật",
              "durationInFrames": 150,
              "comparisonCards": [
                {
                  "name": "Cách Làm Cũ",
                  "badge": "Bất Tiện",
                  "icon": "activity",
                  "pros": ["Quen thuộc"],
                  "cons": ["Mất thời gian", "Hiệu quả thấp"],
                  "isWinner": false
                },
                {
                  "name": "Giải Pháp Mới",
                  "badge": "Ưu Việt",
                  "icon": "sparkles",
                  "pros": ["Nhanh chóng gấp 3 lần", "Tiết kiệm chi phí", "Trải nghiệm mượt mà"],
                  "cons": [],
                  "isWinner": true
                }
              ]
            }
            """;

        public const string TechMetric = """
            {
              "id": "s4",
              "type": "metric-highlight",
              "visualIcon": "zap",
              "title": "Hiệu Quả Thực Tế Đột Phá",
              "narration": "Lời thoại nhấn mạnh thành quả và số liệu ấn tượng",
              "durationInFrames": 120,
              "metric": {
                "value": "10x",
                "prefix": "",
                "suffix": "",
                "label": "Tốc Độ Xử Lý Nhanh Hơn",
                "description": "Giảm thiểu tối đa độ trễ và tối ưu chi phí vận hành máy chủ."
              }
            }
            """;

        public const string AdsMetric = """
            {
              "id": "s4",
              "type": "metric-highlight",
              "visualIcon": "zap",
              "title": "Giá Trị Nổi Bật",
              "narration": "Lời thoại nhấn mạnh ưu đãi hoặc lợi ích cốt lõi cho khách hàng",
              "durationInFrames": 120,
              "metric": {
                "value": "3x",
                "prefix": "",
                "suffix": "",
                "label": "Tiết Kiệm Thời Gian",
                "description": "Giải pháp tối ưu giúp bạn hoàn thành công việc nhẹ nhàng hơn mỗi ngày."
              }
            }
            """;
        public const string TechCodeSnippet = """
            {
              "id": "s5",
              "type": "code-snippet",
              "visualIcon": "terminal",
              "title": "Cấu Hình Thực Tế",
              "narration": "Lời thoại giải thích ý nghĩa dòng lệnh hoặc đoạn cấu hình quan trọng",
              "durationInFrames": 150,
              "codeSnippet": {
                "language": "bash",
                "highlightLine": 2,
                "code": "sudo ufw default deny incoming\nsudo ufw allow 22/tcp\nsudo ufw enable"
              }
            }
            """;

        public const string TechBarChart = """
            {
              "id": "s6",
              "type": "bar-chart",
              "visualIcon": "activity",
              "title": "So Sánh Hiệu Năng Thực Tế",
              "narration": "Lời thoại phân tích sự chênh lệch giữa các phương án",
              "durationInFrames": 150,
              "barItems": [
                { "label": "Shared Hosting", "value": 120, "suffix": " req/s" },
                { "label": "VPS NVMe", "value": 850, "suffix": " req/s" },
                { "label": "Cloud Cluster", "value": 2400, "suffix": " req/s" }
              ]
            }
            """;

        public const string TechKeyTakeaway = """
            {
              "id": "s7",
              "type": "key-takeaway",
              "visualIcon": "layers",
              "title": "Điểm Cốt Lõi Cần Nhớ",
              "narration": "Lời thoại tóm tắt 3 ý quan trọng nhất của chủ đề và kêu gọi theo dõi",
              "durationInFrames": 150,
              "takeaways": [
                "Hiểu đúng cơ chế phân bổ tài nguyên độc lập",
                "Tối ưu chi phí và kiểm soát hoàn toàn cấu hình",
                "Chọn kiến trúc phù hợp quy mô hệ thống"
              ]
            }
            """;
    }
}
