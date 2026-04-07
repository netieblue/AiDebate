using DebateApp.Server.Services.Interfaces;
using DebateApp.Shared.Models;

namespace DebateApp.Server.Services;

public class DebateService : IDebateService
{
    private readonly IChatGptService _chatGpt;
    private readonly IGeminiService  _gemini;
    private readonly IClaudeService  _claude;

    public DebateService(IChatGptService chatGpt, IGeminiService gemini, IClaudeService claude)
    {
        _chatGpt = chatGpt;
        _gemini  = gemini;
        _claude  = claude;
    }

    public async Task<DebateSession> RunDebateAsync(
        string question,
        int roundCount,
        Action<DebateRound>? onRoundCompleted = null,
        Action<string, AiRole>? onStatusChanged = null,
        CancellationToken ct = default)
    {
        var session = new DebateSession
        {
            Question    = question,
            TotalRounds = roundCount
        };

        bool gptActive    = true;
        bool geminiActive = true;

        string? prevGptAnswer    = null;
        string? prevGeminiAnswer = null;

        for (int i = 1; i <= roundCount; i++)
        {
            ct.ThrowIfCancellationRequested();

            NotifyStatus($"Round {i} 진행 중...", AiRole.ChatGpt, onStatusChanged);
            NotifyStatus($"Round {i} 진행 중...", AiRole.Gemini, onStatusChanged);

            var gptTask = gptActive
                ? SafeAsync(() => _chatGpt.GetResponseAsync(question, i, prevGeminiAnswer, ct))
                : Task.FromResult<(string?, string?)>((null, null));

            var geminiTask = geminiActive
                ? SafeAsync(() => _gemini.GetResponseAsync(question, i, prevGptAnswer, ct))
                : Task.FromResult<(string?, string?)>((null, null));

            var results = await Task.WhenAll(gptTask, geminiTask);

            var (gptResult, gptError)    = results[0];
            var (geminiResult, geminiError) = results[1];

            if (gptError    != null) gptActive    = false;
            if (geminiError != null) geminiActive  = false;

            if (!gptActive && !geminiActive)
                throw new InvalidOperationException("양측 AI 모두 응답에 실패했습니다.");

            if (gptResult    != null) prevGptAnswer    = gptResult;
            if (geminiResult != null) prevGeminiAnswer = geminiResult;

            var round = new DebateRound
            {
                RoundNumber     = i,
                ChatGptResponse = gptResult    ?? string.Empty,
                GeminiResponse  = geminiResult ?? string.Empty,
                ChatGptError    = gptError,
                GeminiError     = geminiError,
                IsComplete      = true
            };

            session.Rounds.Add(round);

            NotifyStatus($"Round {i} 완료", AiRole.ChatGpt, onStatusChanged);
            NotifyStatus($"Round {i} 완료", AiRole.Gemini, onStatusChanged);

            onRoundCompleted?.Invoke(round);
        }

        // Claude summarization
        NotifyStatus("최종 결론 작성 중...", AiRole.Claude, onStatusChanged);
        try
        {
            session.ClaudeSummary = await _claude.SummarizeDebateAsync(question, session.Rounds, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            session.ClaudeError = ex.Message;
        }

        return session;
    }

    private static async Task<(string?, string?)> SafeAsync(Func<Task<string>> call)
    {
        try
        {
            return (await call(), null);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return (null, ex.Message);
        }
    }

    private static void NotifyStatus(string message, AiRole role, Action<string, AiRole>? handler)
    {
        try { handler?.Invoke(message, role); }
        catch { /* ignore callback errors */ }
    }
}
