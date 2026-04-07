using DebateApp.Server.Services.Interfaces;
using DebateApp.Server.Settings;
using Microsoft.Extensions.Options;
using Mscc.GenerativeAI;

namespace DebateApp.Server.Services;

public class GeminiService : IGeminiService
{
    private readonly GenerativeModel _model;
    private const int TotalTimeoutSeconds = 120;

    public GeminiService(IOptions<AppSettings> options)
    {
        var s = options.Value;
        var ai = new GoogleAI(apiKey: s.GeminiApiKey, apiVersion: "v1beta");
        _model = ai.GenerativeModel(model: s.GeminiModel);
    }

    public async Task<string> GetResponseAsync(
        string question, int roundNumber, string? opponentPrev, CancellationToken ct = default)
    {
        var prompt = BuildPrompt(question, roundNumber, opponentPrev);

        // Total timeout spans ALL attempts — not reset between retries
        using var totalCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        totalCts.CancelAfter(TimeSpan.FromSeconds(TotalTimeoutSeconds));

        int[] delays = [500, 1000];
        Exception? last = null;

        for (int attempt = 0; attempt <= delays.Length; attempt++)
        {
            totalCts.Token.ThrowIfCancellationRequested();
            try
            {
                var response = await _model.GenerateContent(prompt, cancellationToken: totalCts.Token);
                return response.Text ?? throw new InvalidOperationException("[Gemini] Empty response");
            }
            catch (OperationCanceledException) when (totalCts.IsCancellationRequested && !ct.IsCancellationRequested)
            {
                throw new InvalidOperationException("[Gemini] 응답 시간 초과 (120s)");
            }
            catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.TooManyRequests && attempt < delays.Length)
            {
                last = new InvalidOperationException($"[Gemini] HTTP 429\n{ex.Message}", ex);
                await Task.Delay(delays[attempt], totalCts.Token);
            }
            catch (HttpRequestException ex)
            {
                throw new InvalidOperationException($"[Gemini] HTTP {(int?)ex.StatusCode}\n{ex.Message}", ex);
            }
        }

        throw last!;
    }

    private static string BuildPrompt(string question, int roundNumber, string? opponentPrev)
    {
        if (roundNumber == 1)
        {
            return $"You are Gemini, participating in a structured AI debate. " +
                   $"Debate topic: \"{question}\"\n\n" +
                   "This is Round 1. Present your opening argument. " +
                   "Respond in the same language as the topic. Be concise (2-3 paragraphs).";
        }

        return $"You are Gemini, participating in a structured AI debate. " +
               $"Debate topic: \"{question}\"\n\n" +
               $"This is Round {roundNumber}. " +
               $"Your opponent (ChatGPT) said:\n\"{opponentPrev}\"\n\n" +
               "Respond with a counterargument. " +
               "Respond in the same language as the topic. Be concise (2-3 paragraphs).";
    }
}
