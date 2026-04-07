using DebateApp.Server.Services.Interfaces;
using DebateApp.Server.Session;
using DebateApp.Shared.Hubs;
using DebateApp.Shared.Models;
using Microsoft.AspNetCore.SignalR;

namespace DebateApp.Server.Hubs;

public class DebateHub : Hub<IDebateHubClient>
{
    private readonly IDebateService    _debateService;
    private readonly DebateSessionStore _store;
    private readonly ILogger<DebateHub> _logger;

    public DebateHub(IDebateService debateService, DebateSessionStore store, ILogger<DebateHub> logger)
    {
        _debateService = debateService;
        _store         = store;
        _logger        = logger;
    }

    /// <summary>
    /// Starts a debate session. Runs the debate on a background thread and returns immediately.
    /// Progress is pushed via SignalR messages.
    /// </summary>
    public async Task StartDebate(string question, int roundCount)
    {
        if (string.IsNullOrWhiteSpace(question))
        {
            await Clients.Caller.DebateError("토론 주제를 입력해주세요.");
            return;
        }

        roundCount = Math.Clamp(roundCount, 1, 5);

        var connectionId = Context.ConnectionId;
        var cts = _store.GetOrCreate(connectionId);
        var sessionId = Guid.NewGuid().ToString();

        await Clients.Caller.SessionStarted(sessionId);

        // Run debate on background thread — do NOT await in the hub method
        _ = Task.Run(async () =>
        {
            try
            {
                var session = await _debateService.RunDebateAsync(
                    question,
                    roundCount,
                    onRoundCompleted: round =>
                    {
                        _ = Clients.Client(connectionId).RoundCompleted(round);
                    },
                    onStatusChanged: (message, role) =>
                    {
                        _ = Clients.Client(connectionId).StatusChanged(message, (int)role);
                    },
                    ct: cts.Token);

                try { await Clients.Client(connectionId).DebateCompleted(session); } catch { }
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("Debate {SessionId} cancelled for connection {ConnectionId}", sessionId, connectionId);
                try { await Clients.Client(connectionId).DebateCancelled(); } catch { }
                return;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Debate {SessionId} failed for connection {ConnectionId}", sessionId, connectionId);
                try { await Clients.Client(connectionId).DebateError(ex.Message); } catch { }
                return;
            }
        }, cts.Token);
    }

    /// <summary>
    /// Cancels the active debate for the current connection.
    /// </summary>
    public Task CancelDebate()
    {
        _store.Cancel(Context.ConnectionId);
        return Task.CompletedTask;
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        _store.Cancel(Context.ConnectionId);
        _store.Remove(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }
}
