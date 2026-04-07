using DebateApp.Shared.Models;

namespace DebateApp.Shared.Hubs;

/// <summary>
/// Strongly-typed SignalR hub client interface.
/// Server calls these methods on connected clients.
/// </summary>
public interface IDebateHubClient
{
    Task SessionStarted(string sessionId);
    Task StatusChanged(string message, int role);   // role is (int)AiRole
    Task RoundCompleted(DebateRound round);
    Task DebateCompleted(DebateSession session);
    Task DebateError(string message);
    Task DebateCancelled();
}
