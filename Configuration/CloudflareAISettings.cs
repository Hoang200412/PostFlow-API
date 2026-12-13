namespace PostFlow.Configuration;

public class CloudflareAISettings
{
    public const string SectionName = "CloudflareAI";

    public bool Enabled { get; set; } = true;
    public string AccountId { get; set; } = string.Empty;
    public string ApiToken { get; set; } = string.Empty;
    public string Model { get; set; } = "@cf/black-forest-labs/flux-1-schnell";
    public int Steps { get; set; } = 4;
    public int TimeoutSeconds { get; set; } = 60;
    public bool FallbackToGemini { get; set; } = false;
}
