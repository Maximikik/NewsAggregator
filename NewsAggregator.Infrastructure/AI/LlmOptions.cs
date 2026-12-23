namespace NewsAggregator.Infrastructure.Ai;

public sealed class LlmOptions
{
    public const string SectionName = "Llm";

    public string ApiKey { get; init; } = "";

    public string Model { get; init; } = "claude-haiku-5-5";

    public string Endpoint { get; init; } = "https://api.anthropic.com/v1/messages";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);
}