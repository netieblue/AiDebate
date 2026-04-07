namespace DebateApp.Shared.Models;

public class DebateRound
{
    public int     RoundNumber     { get; init; }
    public string  ChatGptResponse { get; set; } = string.Empty;
    public string  GeminiResponse  { get; set; } = string.Empty;
    public string? ChatGptError    { get; set; }
    public string? GeminiError     { get; set; }
    public bool    IsComplete      { get; set; }
}
