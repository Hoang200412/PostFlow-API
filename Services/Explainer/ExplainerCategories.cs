namespace PostFlow.Services.Explainer
{
    public static class ExplainerCategories
    {
        public const string Tech = "tech";
        public const string Story = "story";
        public const string Ads = "ads";

        public static bool IsTech(string? category) => Is(category, Tech);

        public static bool IsStory(string? category) => Is(category, Story);

        public static bool IsAds(string? category) => Is(category, Ads);

        public static string Normalize(string? category)
        {
            if (IsStory(category)) return Story;
            if (IsAds(category)) return Ads;
            return Tech;
        }

        private static bool Is(string? category, string expected) =>
            string.Equals(category?.Trim(), expected, StringComparison.OrdinalIgnoreCase);
    }
}
