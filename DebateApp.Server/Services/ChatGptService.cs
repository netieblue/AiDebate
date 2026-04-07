using System.ClientModel;
using DebateApp.Server.Services.Interfaces;
using DebateApp.Server.Settings;
using Microsoft.Extensions.Options;
using OpenAI.Chat;

namespace DebateApp.Server.Services;

public class ChatGptService : IChatGptService
{
    private readonly ChatClient _client;
    private const int TimeoutSeconds = 30;

    public ChatGptService(IOptions<AppSettings> options)
    {
        var s = options.Value;
        _client = new ChatClient(s.OpenAiModel, s.OpenAiApiKey);
    }

    public async Task<string> GetResponseAsync(
        string question, int roundNumber, string? opponentPrev, CancellationToken ct = default)
    {
        var messages = BuildMessages(question, roundNumber, opponentPrev);

        int[] delays = [500, 1000];
        Exception? last = null;

        for (int attempt = 0; attempt <= delays.Length; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(TimeoutSeconds));

                var result = await _client.CompleteChatAsync(messages, cancellationToken: timeoutCts.Token);
                return result.Value.Content[0].Text;
            }
            catch (ClientResultException ex) when ((int)ex.Status == 429 && attempt < delays.Length)
            {
                last = new InvalidOperationException($"[ChatGPT] HTTP {(int)ex.Status}\n{ex.Message}", ex);
                await Task.Delay(delays[attempt], ct);
            }
            catch (ClientResultException ex)
            {
                throw new InvalidOperationException($"[ChatGPT] HTTP {(int)ex.Status}\n{ex.Message}", ex);
            }
        }

        throw last!;
    }

    private static List<ChatMessage> BuildMessages(string question, int roundNumber, string? opponentPrev)
    {
        var system = new SystemChatMessage(
            "You are ChatGPT, participating in a structured AI debate. " +
            "Give clear, concise, and well-reasoned arguments. " +
            "Respond in the same language as the debate topic.");

        if (roundNumber == 1)
        {
            return
            [
                system,
                new UserChatMessage(
                    $"Debate topic: \"{question}\"\n\n" +
                    "This is Round 1. Present your opening argument in support of or against the topic. " +
                    "Be concise (2-3 paragraphs).")
            ];
        }

        return
        [
            system,
            new UserChatMessage(
                $"Debate topic: \"{question}\"\n\n" +
                $"This is Round {roundNumber}. " +
                $"Your opponent (Gemini) said:\n\"{opponentPrev}\"\n\n" +
                "Respond to their argument with a counterargument. Be concise (2-3 paragraphs).")
        ];
    }
}
