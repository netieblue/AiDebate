namespace DebateApp.Shared.Models;

public class DebateSession
{
    public Guid              Id            { get; init; } = Guid.NewGuid();
    public string            Question      { get; init; } = string.Empty;
    public int               TotalRounds   { get; init; }
    public List<DebateRound> Rounds        { get; init; } = [];
    public string            ClaudeSummary { get; set; }  = string.Empty;
    public string?           ClaudeError   { get; set; }
    public DateTime          StartedAt     { get; init; } = DateTime.UtcNow;
}
