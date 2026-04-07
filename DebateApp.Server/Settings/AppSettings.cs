namespace DebateApp.Server.Settings;

public class AppSettings
{
    public string OpenAiApiKey { get; init; } = string.Empty;
    public string GeminiApiKey { get; init; } = string.Empty;
    public string AnthropicKey { get; init; } = string.Empty;
    public string OpenAiModel  { get; init; } = "gpt-4o";
    public string GeminiModel  { get; init; } = "gemini-2.5-flash";
    public string ClaudeModel  { get; init; } = "claude-sonnet-4-6";
}
