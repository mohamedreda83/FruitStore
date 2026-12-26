using System.Text;
using System.Text.Json;
using FruitStore.Interfaces;

namespace FruitStore.Services;

/// <summary>
/// Calls OpenRouter (https://openrouter.ai) — a single OpenAI-compatible API that
/// routes to whichever underlying model you configure, including free-tier models
/// (e.g. "google/gemini-2.5-flash", or any model suffixed ":free" on OpenRouter).
/// The reply is always grounded in real product data passed in as
/// <paramref name="groundingContext"/> — the model is instructed not to invent
/// prices, stock, or products that weren't given to it.
///
/// The key and model come from the admin panel (Settings > المساعد الذكي), stored encrypted; until one is
/// saved there, from AiChat:OpenRouter in the server settings. Without a key the assistant answers from the database only.
/// </summary>
public class OpenRouterChatService : IAiChatService
{
    private const string ApiUrl = "https://openrouter.ai/api/v1/chat/completions";

    private readonly HttpClient _http;
    private readonly ILogger<OpenRouterChatService> _logger;
    private readonly IntegrationSettingsService _settings;

    public OpenRouterChatService(HttpClient http, IntegrationSettingsService settings, ILogger<OpenRouterChatService> logger)
    {
        _http = http;
        _settings = settings;
        _logger = logger;

        // OpenRouter reads this purely for its own usage pages.
        _http.DefaultRequestHeaders.TryAddWithoutValidation("X-Title", "FruitStore AI Assistant");
    }

    public async Task<(string? Reply, string? FailReason)> GetReplyWithDiagnosticsAsync(
        string userMessage, string groundingContext, IReadOnlyList<ChatTurn> history, CancellationToken ct = default)
    {
        var (apiKey, model) = await _settings.GetAiAsync();
        if (apiKey.Length == 0) return (null, "لا يوجد مفتاح OpenRouter API مضبوط.");

        try
        {
            const string systemPrompt =
                "إنت مساعد تسوّق ذكي لمتجر فواكه اسمه فكهاني العبد. " +
                "بترد باللهجة المصرية العامية، بأسلوب ودود ومختصر (سطرين لتلاتة كحد أقصى)، من غير مقدمات طويلة. " +
                "استخدم فقط البيانات الحقيقية اللي هبعتهالك تحت 'بيانات المتجر' — دي بيانات حية من قاعدة البيانات. " +
                "ممنوع تخترع أسعار أو منتجات أو كميات مخزون مش موجودة في البيانات دي. " +
                "لو السؤال مش متعلق بالمتجر أو الفاكهة، رجّع المستخدم بلطف لموضوع التسوق. " +
                "متستخدمش Markdown أو نجوم أو عناوين. " +
                "فاكر كل حاجة اتقالت قبل كده في نفس المحادثة (زي اسم العميل أو تفضيلاته) واستخدمها في ردك لو مناسب.";

            // Fresh grounding data (current prices/stock) is attached to the CURRENT
            // user turn only — prior turns are replayed as-is from history so the
            // model has the full back-and-forth (including its own earlier replies)
            // without re-sending stale product data for old turns.
            var fullUserTurn =
                $"بيانات المتجر (حقيقية من قاعدة البيانات، لحظة السؤال ده):\n{groundingContext}\n\n" +
                $"سؤال العميل: {userMessage}";

            // OpenAI-compatible chat format: one flat "messages" array, system message
            // first, then alternating user/assistant turns in order. OpenRouter's own
            // role naming is "assistant" (not Gemini's "model"), so map it here.
            var messages = new List<object> { new { role = "system", content = systemPrompt } };
            foreach (var turn in history)
            {
                if (string.IsNullOrWhiteSpace(turn.Text)) continue;
                var role = turn.Role == "model" ? "assistant" : "user";
                messages.Add(new { role, content = turn.Text });
            }
            messages.Add(new { role = "user", content = fullUserTurn });

            var requestBody = new
            {
                model,
                messages,
                temperature = 0.55,
                max_tokens = 220
            };

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(12));

            var json = JsonSerializer.Serialize(requestBody);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");

            using var request = new HttpRequestMessage(HttpMethod.Post, ApiUrl) { Content = content };
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);

            HttpResponseMessage response;
            try
            {
                response = await _http.SendAsync(request, cts.Token);
            }
            catch (TaskCanceledException) when (cts.IsCancellationRequested)
            {
                _logger.LogWarning("OpenRouter API call timed out.");
                return (null, "انتهت مهلة الاتصال بالموديل (timeout).");
            }

            using (response)
            {
                var responseBody = await response.Content.ReadAsStringAsync(ct);

                if (!response.IsSuccessStatusCode)
                {
                    // Surface the exact reason: bad key (401), no credits / model needs
                    // payment (402), bad model slug (404), rate limited (429), etc. — this
                    // is what usually explains "it keeps giving the old fallback answers".
                    _logger.LogWarning(
                        "OpenRouter API returned {Status} for model {Model}: {Body}",
                        response.StatusCode, model, Truncate(responseBody, 500));

                    var reason = response.StatusCode switch
                    {
                        System.Net.HttpStatusCode.Unauthorized
                            => "مفتاح الـ API مرفوض (401) — انسخه تاني بالظبط من openrouter.ai/keys (من غير مسافات زيادة).",
                        System.Net.HttpStatusCode.PaymentRequired
                            => $"الموديل '{model}' محتاج رصيد/دفع (402) — جرّب موديل مجاني زي 'google/gemini-2.5-flash' أو موديل بلاحقة ':free'.",
                        System.Net.HttpStatusCode.NotFound
                            => $"اسم الموديل '{model}' غير موجود على OpenRouter (404) — تأكد من الاسم في openrouter.ai/models.",
                        System.Net.HttpStatusCode.TooManyRequests
                            => "تم تجاوز الحد المسموح به دلوقتي (429) — جرّب تاني بعد شوية.",
                        _ => $"فشل الاتصال بالموديل: {(int)response.StatusCode} {response.StatusCode}."
                    };
                    return (null, reason);
                }

                using var doc = JsonDocument.Parse(responseBody);
                var root = doc.RootElement;

                if (!root.TryGetProperty("choices", out var choices) || choices.GetArrayLength() == 0)
                {
                    _logger.LogWarning("OpenRouter returned no choices. Raw: {Body}", Truncate(responseBody, 500));
                    return (null, "الموديل مردش بإجابة.");
                }

                var text = choices[0]
                    .GetProperty("message")
                    .GetProperty("content")
                    .GetString();

                if (string.IsNullOrWhiteSpace(text))
                    return (null, "رد الموديل كان فاضي.");

                return (text.Trim(), null);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "OpenRouter chat call failed unexpectedly.");
            return (null, $"استثناء غير متوقع: {ex.Message}");
        }
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max] + "…";
}
