namespace FruitStore.Interfaces;

/// <summary>
/// One turn of a conversation, kept in the order it happened.
/// Role is either "user" or "model" — a provider-agnostic pair every
/// IAiChatService implementation maps to whatever its own API expects
/// (e.g. OpenAI/OpenRouter-style APIs use "assistant" instead of "model").
/// </summary>
public class ChatTurn
{
    public string Role { get; set; } = "user"; // "user" | "model"
    public string Text { get; set; } = string.Empty;
}

/// <summary>
/// Wraps a real generative AI model call. Implementations should be safe to fail:
/// on any error / missing API key, return (null, reason) so callers can fall back
/// to a deterministic, database-only reply.
/// </summary>
public interface IAiChatService
{
    bool IsConfigured { get; }

    /// <summary>
    /// Asks the model to write a short, friendly Egyptian-Arabic reply using ONLY
    /// the supplied grounding context (real product data pulled from the database),
    /// AND the prior turns of this same conversation so follow-up questions ("what's
    /// the best product FOR ME", after the person said their name/preferences earlier)
    /// are answered with that context in mind rather than as an isolated request.
    /// Returns (reply, null) on success, or (null, reason) if the call failed —
    /// the reason is safe, non-sensitive text meant for server logs / dev diagnostics.
    /// </summary>
    Task<(string? Reply, string? FailReason)> GetReplyWithDiagnosticsAsync(
        string userMessage, string groundingContext, IReadOnlyList<ChatTurn> history, CancellationToken ct = default);
}
