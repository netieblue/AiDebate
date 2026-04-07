using System.Collections.Concurrent;

namespace DebateApp.Server.Session;

/// <summary>
/// Maps SignalR connectionId → CancellationTokenSource.
/// Allows cancellation by connectionId and automatic cleanup on disconnect.
/// </summary>
public class DebateSessionStore
{
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _sessions = new();

    public CancellationTokenSource GetOrCreate(string connectionId)
    {
        return _sessions.GetOrAdd(connectionId, _ => new CancellationTokenSource());
    }

    public void Cancel(string connectionId)
    {
        if (_sessions.TryGetValue(connectionId, out var cts))
            cts.Cancel();
    }

    public void Remove(string connectionId)
    {
        if (_sessions.TryRemove(connectionId, out var cts))
            cts.Dispose();
    }
}
