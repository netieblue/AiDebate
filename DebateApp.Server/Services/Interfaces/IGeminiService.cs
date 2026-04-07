namespace DebateApp.Server.Services.Interfaces;

public interface IGeminiService
{
    Task<string> GetResponseAsync(
        string question,
        int roundNumber,
        string? opponentPrev,
        CancellationToken ct = default);
}
