namespace EduPlatform.Modules.Intelligence.Infrastructure.Answers;

public sealed class AnthropicOptions
{
    public const string SectionName = "Anthropic";

    public string ApiKey { get; set; } = string.Empty;

    public string Model { get; set; } = "claude-opus-5-5";

    public int MaxTokens { get; set; } = 4000;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);
}
