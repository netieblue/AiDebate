using DebateApp.Shared.Models;
using Microsoft.AspNetCore.SignalR.Client;

namespace DebateApp.Client.Services;

/// <summary>
/// Wraps the SignalR HubConnection for the debate hub.
/// Registered as Singleton — connection persists for the app lifetime.
/// </summary>
public class DebateHubService : IAsyncDisposable
{
    private HubConnection? _connection;

    public event Func<string, Task>?       OnSessionStarted;
    public event Func<string, int, Task>?  OnStatusChanged;
    public event Func<DebateRound, Task>?  OnRoundCompleted;
    public event Func<DebateSession, Task>? OnDebateCompleted;
    public event Func<string, Task>?       OnDebateError;
    public event Func<Task>?               OnDebateCancelled;

    public HubConnectionState State =>
        _connection?.State ?? HubConnectionState.Disconnected;

    public async Task ConnectAsync(string hubUrl)
    {
        if (_connection is not null)
            return;

        _connection = new HubConnectionBuilder()
            .WithUrl(hubUrl)
            .WithAutomaticReconnect([TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10)])
            .Build();

        _connection.On<string>("SessionStarted",
            sessionId => OnSessionStarted?.Invoke(sessionId) ?? Task.CompletedTask);

        _connection.On<string, int>("StatusChanged",
            (message, role) => OnStatusChanged?.Invoke(message, role) ?? Task.CompletedTask);

        _connection.On<DebateRound>("RoundCompleted",
            round => OnRoundCompleted?.Invoke(round) ?? Task.CompletedTask);

        _connection.On<DebateSession>("DebateCompleted",
            session => OnDebateCompleted?.Invoke(session) ?? Task.CompletedTask);

        _connection.On<string>("DebateError",
            message => OnDebateError?.Invoke(message) ?? Task.CompletedTask);

        _connection.On("DebateCancelled",
            () => OnDebateCancelled?.Invoke() ?? Task.CompletedTask);

        await _connection.StartAsync();
    }

    public async Task StartDebateAsync(string question, int roundCount)
    {
        if (_connection is null) throw new InvalidOperationException("Hub not connected.");
        await _connection.InvokeAsync("StartDebate", question, roundCount);
    }

    public async Task CancelDebateAsync()
    {
        if (_connection is null) return;
        await _connection.InvokeAsync("CancelDebate");
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
            await _connection.DisposeAsync();
    }
}
