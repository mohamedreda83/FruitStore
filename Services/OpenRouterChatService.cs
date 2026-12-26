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
/// Get a free key: https://openrouter.ai/keys
/// Configure it in appsettings.json:
///   "AiChat": { "OpenRouter": { "ApiKey": "sk-or-v1-...", "Model": "google/gemini-2.5-flash" } }
/// (or user-secrets / env vars "AiChat__OpenRouter__ApiKey" / "AiChat__OpenRouter__Model"
/// in production — never commit a real key to source control).
/// If the key is empty, IsConfigured is false and the controller automatically
/// falls back to the deterministic, database-only reply.
/// </summary>
public class OpenRouterChatService : IAiChatService
{
    private const string ApiUrl = "https://openrouter.ai/api/v1/chat/completions";

    private readonly HttpClient _http;
    private readonly ILogger<OpenRouterChatService> _logger;
    private readonly string _apiKey;
    private readonly string _model;

    public OpenRouterChatService(HttpClient http, IConfiguration config, ILogger<OpenRouterChatService> logger)
    {
        _http = http;
        _logger = logger;
        _apiKey = (config["AiChat:OpenRouter:ApiKey"] ?? string.Empty).Trim();
        _model = string.IsNullOrWhiteSpace(config["AiChat:OpenRouter:Model"])
            ? "google/gemini-2.5-flash"
            : config["AiChat:OpenRouter:Model"]!.Trim();

        // OpenRouter reads these purely for its own leaderboard/analytics — sending
        // them is optional but avoids a console warning on their side and costs nothing.
        if (!_http.DefaultRequestHeaders.Contains("HTTP-Referer"))
            _http.DefaultRequestHeaders.TryAddWithoutValidation("HTTP-Referer", "https://fruitstore.local");
        if (!_http.DefaultRequestHeaders.Contains("X-Title"))
            _http.DefaultRequestHeaders.TryAddWithoutValidation("X-Title", "FruitStore AI Assistant");

        if (IsConfigured && !_apiKey.StartsWith("sk-or-"))
        {
            // Every OpenRouter key issued today starts with "sk-or-v1-…" — flag anything
            // that clearly isn't that shape rather than silently failing at call time.
            _logger.LogWarning(
                "AiChat:OpenRouter:ApiKey doesn't look like an OpenRouter key (should start with 'sk-or-'). " +
                "Copy it again from https://openrouter.ai/keys.");
        }
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_apiKey);

    public async Task<(string? Reply, string? FailReason)> GetReplyWithDiagnosticsAsync(
        string userMessage, string groundingContext, IReadOnlyList<ChatTurn> history, CancellationToken ct = default)
    {
        if (!IsConfigured) return (null, "لا يوجد مفتاح OpenRouter API مضبوط.");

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
                model = _model,
                messages,
                temperature = 0.55,
                max_tokens = 220
            };

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(12));

            var json = JsonSerializer.Serialize(requestBody);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");

            using var request = new HttpRequestMessage(HttpMethod.Post, ApiUrl) { Content = content };
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _apiKey);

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
                        response.StatusCode, _model, Truncate(responseBody, 500));

                    var reason = response.StatusCode switch
                    {
                        System.Net.HttpStatusCode.Unauthorized
                            => "مفتاح الـ API مرفوض (401) — انسخه تاني بالظبط من openrouter.ai/keys (من غير مسافات زيادة).",
                        System.Net.HttpStatusCode.PaymentRequired
                            => $"الموديل '{_model}' محتاج رصيد/دفع (402) — جرّب موديل مجاني زي 'google/gemini-2.5-flash' أو موديل بلاحقة ':free'.",
                        System.Net.HttpStatusCode.NotFound
                            => $"اسم الموديل '{_model}' غير موجود على OpenRouter (404) — تأكد من الاسم في openrouter.ai/models.",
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
