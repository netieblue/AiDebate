using System.Net.Http.Json;
using System.Text.Json.Serialization;
using DebateApp.Server.Services.Interfaces;
using DebateApp.Server.Settings;
using DebateApp.Shared.Models;
using Microsoft.Extensions.Options;

namespace DebateApp.Server.Services;

public class ClaudeService : IClaudeService
{
    private readonly HttpClient _http;
    private readonly AppSettings _settings;
    private const string ApiUrl = "https://api.anthropic.com/v1/messages";
    private const int TimeoutSeconds = 60;
    private const int MaxAttempts = 4;

    public ClaudeService(HttpClient http, IOptions<AppSettings> options)
    {
        _http = http;
        _settings = options.Value;
        _http.DefaultRequestHeaders.Add("x-api-key", _settings.AnthropicKey);
        _http.DefaultRequestHeaders.Add("anthropic-version", "2023-06-01");
    }

    public async Task<string> SummarizeDebateAsync(
        string question, List<DebateRound> rounds, CancellationToken ct = default)
    {
        var transcript = BuildTranscript(question, rounds);
        var requestBody = new
        {
            model   = _settings.ClaudeModel,
            max_tokens = 2048,
            messages = new[]
            {
                new { role = "user", content = transcript }
            }
        };

        int[] delays = [500, 1000, 2000];
        Exception? last = null;

        for (int attempt = 0; attempt < MaxAttempts; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(TimeoutSeconds));

                var response = await _http.PostAsJsonAsync(ApiUrl, requestBody, timeoutCts.Token);

                if (!response.IsSuccessStatusCode)
                {
                    var body = await response.Content.ReadAsStringAsync(ct);
                    if ((int)response.StatusCode == 429 && attempt < delays.Length)
                    {
                        last = new InvalidOperationException($"[Claude] HTTP 429\n{body}");
                        await Task.Delay(delays[attempt], ct);
                        continue;
                    }
                    throw new InvalidOperationException($"[Claude] HTTP {(int)response.StatusCode}\n{body}");
                }

                var result = await response.Content.ReadFromJsonAsync<AnthropicResponse>(cancellationToken: ct);
                return result?.Content?.FirstOrDefault()?.Text
                       ?? throw new InvalidOperationException("[Claude] Empty response");
            }
            catch (InvalidOperationException) { throw; }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) when (attempt < delays.Length)
            {
                last = ex;
                await Task.Delay(delays[attempt], ct);
            }
        }

        throw last!;
    }

    private static string BuildTranscript(string question, List<DebateRound> rounds)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"You are Claude, acting as a neutral debate moderator and judge.");
        sb.AppendLine($"The debate topic was: \"{question}\"");
        sb.AppendLine();
        sb.AppendLine("Here is the full debate transcript:");
        sb.AppendLine();

        foreach (var round in rounds)
        {
            sb.AppendLine($"=== Round {round.RoundNumber} ===");

            if (round.ChatGptError != null)
                sb.AppendLine($"[ChatGPT] ERROR: {round.ChatGptError}");
            else
                sb.AppendLine($"[ChatGPT]:\n{round.ChatGptResponse}");

            sb.AppendLine();

            if (round.GeminiError != null)
                sb.AppendLine($"[Gemini] ERROR: {round.GeminiError}");
            else
                sb.AppendLine($"[Gemini]:\n{round.GeminiResponse}");

            sb.AppendLine();
        }

        sb.AppendLine("Please provide a balanced, objective summary of the debate. " +
                      "Identify the strongest arguments from each side, evaluate the quality of reasoning, " +
                      "and give your verdict on which side made the more compelling case overall. " +
                      "Respond in the same language as the debate topic.");

        return sb.ToString();
    }

    private sealed class AnthropicResponse
    {
        [JsonPropertyName("content")]
        public List<AnthropicContent>? Content { get; init; }
    }

    private sealed class AnthropicContent
    {
        [JsonPropertyName("text")]
        public string? Text { get; init; }
    }
}
