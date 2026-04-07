using DebateApp.Shared.Models;

namespace DebateApp.Server.Services.Interfaces;

public interface IDebateService
{
    Task<DebateSession> RunDebateAsync(
        string question,
        int roundCount,
        Action<DebateRound>? onRoundCompleted = null,
        Action<string, AiRole>? onStatusChanged = null,
        CancellationToken ct = default);
}
