using DebateApp.Shared.Models;

namespace DebateApp.Client.Services;

/// <summary>
/// Client-side debate state — replaces WPF MainViewModel.
/// Registered as Scoped. Components call StateHasChanged() after mutations.
/// </summary>
public class DebateStateService
{
    public string Question   { get; set; } = string.Empty;
    public int    RoundCount { get; set; } = 3;
    public bool   IsDebating { get; private set; }
    public string ErrorMessage { get; private set; } = string.Empty;

    public AiPanelState ChatGptPanel { get; } = new("ChatGPT");
    public AiPanelState GeminiPanel  { get; } = new("Gemini");
    public ClaudeState  Claude       { get; } = new();

    public void ResetState()
    {
        IsDebating   = true;
        ErrorMessage = string.Empty;

        ChatGptPanel.Reset();
        GeminiPanel.Reset();
        Claude.Reset();
    }

    public void HandleSessionStarted(string sessionId)
    {
        // sessionId available for future use (e.g. reconnection)
    }

    public void HandleStatusChanged(string message, int roleInt)
    {
        var role = (AiRole)roleInt;
        switch (role)
        {
            case AiRole.ChatGpt:
                ChatGptPanel.StatusText = message;
                ChatGptPanel.IsLoading  = message.Contains("진행");
                break;
            case AiRole.Gemini:
                GeminiPanel.StatusText = message;
                GeminiPanel.IsLoading  = message.Contains("진행");
                break;
            case AiRole.Claude:
                Claude.IsLoading = message.Contains("작성");
                Claude.Status    = message;
                break;
        }
    }

    public void HandleRoundCompleted(DebateRound round)
    {
        // ChatGPT side
        var gptEntry = ChatGptPanel.GetOrCreate(round.RoundNumber);
        if (round.ChatGptError != null)
        {
            gptEntry.SetError(round.ChatGptError);
            if (!ChatGptPanel.HasFailed)
            {
                ChatGptPanel.HasFailed     = true;
                ChatGptPanel.FailureReason = round.ChatGptError;
            }
        }
        else
        {
            gptEntry.SetResult(round.ChatGptResponse);
        }

        // Gemini side
        var geminiEntry = GeminiPanel.GetOrCreate(round.RoundNumber);
        if (round.GeminiError != null)
        {
            geminiEntry.SetError(round.GeminiError);
            if (!GeminiPanel.HasFailed)
            {
                GeminiPanel.HasFailed     = true;
                GeminiPanel.FailureReason = round.GeminiError;
            }
        }
        else
        {
            geminiEntry.SetResult(round.GeminiResponse);
        }
    }

    public void HandleDebateCompleted(DebateSession session)
    {
        IsDebating = false;

        ChatGptPanel.IsLoading = false;
        GeminiPanel.IsLoading  = false;
        Claude.IsLoading       = false;

        if (session.ClaudeError != null)
            Claude.Error = session.ClaudeError;
        else
            Claude.Summary = session.ClaudeSummary;
    }

    public void HandleDebateError(string message)
    {
        IsDebating             = false;
        ErrorMessage           = message;
        ChatGptPanel.IsLoading = false;
        GeminiPanel.IsLoading  = false;
        Claude.IsLoading       = false;
    }

    public void HandleDebateCancelled()
    {
        IsDebating             = false;
        ChatGptPanel.IsLoading = false;
        GeminiPanel.IsLoading  = false;
        Claude.IsLoading       = false;
    }
}

// ---------------------------------------------------------------------------
// State objects (replaces WPF ViewModels)
// ---------------------------------------------------------------------------

public class AiPanelState(string title)
{
    public string Title         { get; } = title;
    public bool   IsLoading     { get; set; }
    public string StatusText    { get; set; } = string.Empty;
    public bool   HasFailed     { get; set; }
    public string FailureReason { get; set; } = string.Empty;

    public List<RoundEntryState> Rounds { get; } = [];

    public RoundEntryState GetOrCreate(int roundNumber)
    {
        var existing = Rounds.FirstOrDefault(r => r.RoundNumber == roundNumber);
        if (existing is not null) return existing;

        var entry = new RoundEntryState(roundNumber);
        Rounds.Add(entry);
        return entry;
    }

    public void Reset()
    {
        IsLoading     = false;
        StatusText    = string.Empty;
        HasFailed     = false;
        FailureReason = string.Empty;
        Rounds.Clear();
    }
}

public class RoundEntryState(int roundNumber)
{
    public int    RoundNumber { get; } = roundNumber;
    public string Text        { get; private set; } = string.Empty;
    public bool   IsLoading   { get; private set; } = true;
    public bool   HasError    { get; private set; }
    public string ErrorText   { get; private set; } = string.Empty;

    public void SetResult(string text)
    {
        Text      = text;
        IsLoading = false;
        HasError  = false;
    }

    public void SetError(string error)
    {
        ErrorText = error;
        HasError  = true;
        IsLoading = false;
    }
}

public class ClaudeState
{
    public bool   IsLoading { get; set; }
    public string Status    { get; set; } = string.Empty;
    public string Summary   { get; set; } = string.Empty;
    public string Error     { get; set; } = string.Empty;

    public void Reset()
    {
        IsLoading = false;
        Status    = string.Empty;
        Summary   = string.Empty;
        Error     = string.Empty;
    }
}
