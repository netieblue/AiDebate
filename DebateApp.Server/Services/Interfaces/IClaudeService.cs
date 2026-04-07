using DebateApp.Shared.Models;

namespace DebateApp.Server.Services.Interfaces;

public interface IClaudeService
{
    Task<string> SummarizeDebateAsync(
        string question,
        List<DebateRound> rounds,
        CancellationToken ct = default);
}
