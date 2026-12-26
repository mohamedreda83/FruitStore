using System.Text;
using System.Text.Json;
using FruitStore.Interfaces;
using FruitStore.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FruitStore.Controllers;

/// <summary>
/// Powers the floating AI shopping assistant.
/// Flow: 1) pull real, relevant products from the database for the user's message,
///       2) hand that data — PLUS the conversation so far — to a real generative
///          model (Gemini) as grounding context so the reply is natural, factually
///          accurate, AND aware of everything said earlier in the same session,
///       3) if no API key is configured or the call fails for any reason, fall back
///          to a deterministic reply built directly from the same database data —
///          the assistant never goes offline and never invents information.
///
/// Conversation memory: history is kept server-side in the person's session (the
/// same mechanism already used for the cart), never trusted from the client, and
/// survives opening/closing the chat panel or navigating between pages — it only
/// resets when the person explicitly starts a new conversation (Reset) or their
/// session expires/ends.
/// </summary>
public class AIAssistantController : Controller
{
    private const int MaxMessageLength = 300;

    // Bounds how much history is kept/replayed per request — enough for real
    // multi-turn context, small enough to keep prompts fast and cheap.
    private const int MaxHistoryTurns = 16;
    private const string HistorySessionKey = "AiChatHistory";

    private readonly IProductRepository _productRepo;
    private readonly IAiChatService _ai;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<AIAssistantController> _logger;

    public AIAssistantController(
        IProductRepository productRepo,
        IAiChatService ai,
        IWebHostEnvironment env,
        ILogger<AIAssistantController> logger)
    {
        _productRepo = productRepo;
        _ai = ai;
        _env = env;
        _logger = logger;
    }

    public class ProductSuggestion
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Category { get; set; } = "";
        public decimal Price { get; set; }
        public decimal? OfferPrice { get; set; }
        public bool HasOffer { get; set; }
        public string Unit { get; set; } = "";
        public bool InStock { get; set; }
        public string? Image { get; set; }
    }

    [HttpPost, ValidateAntiForgeryToken]
    [EnableRateLimiting("ai")]
    public async Task<IActionResult> Ask([FromForm] string? message, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return Json(new { reply = "اسألني عن أي فاكهة، سعرها، أو العروض المتاحة 🍎", products = Array.Empty<ProductSuggestion>(), aiPowered = false });
        }

        // Defensive cap: bounds cost/abuse and keeps prompts small & fast
        message = message.Trim();
        if (message.Length > MaxMessageLength)
            message = message[..MaxMessageLength];

        var all = (await _productRepo.GetAllAsync(false)).ToList();
        var lower = message.ToLower();

        var categories = all
            .Select(p => p.Category)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct()
            .ToList();

        // ── Step 1: retrieve real, relevant data from the database ──────────
        var (matched, deterministicReply) = RetrieveFromDatabase(all, categories, lower);

        // ── Step 2: load this session's conversation so far ─────────────────
        // Kept server-side (ASP.NET Session — the same mechanism the cart uses),
        // never trusted from the client. This is what makes the assistant
        // "conversation-aware": every earlier user message and every earlier
        // assistant reply in THIS browser session is replayed to the model as
        // real prior turns, not just described in a paragraph.
        var history = LoadHistory();

        // ── Step 3: try a real generative model, grounded in that data + history ──
        string reply = deterministicReply;
        bool aiPowered = false;
        string? debugReason = null;

        if (_ai.IsConfigured)
        {
            var context = BuildGroundingContext(all, categories, matched);
            var (aiReply, failReason) = await _ai.GetReplyWithDiagnosticsAsync(message, context, history, ct);
            if (!string.IsNullOrWhiteSpace(aiReply))
            {
                reply = aiReply;
                aiPowered = true;
            }
            else
            {
                debugReason = failReason;
                _logger.LogWarning("AI assistant fell back to database-only reply. Reason: {Reason}", failReason);
            }
        }
        else
        {
            debugReason = "لا يوجد مفتاح OpenRouter API مضبوط في AiChat:OpenRouter:ApiKey.";
        }

        // ── Step 4: persist this turn (both sides) so the NEXT message in this
        // session continues the same conversation — including across closing
        // and reopening the chat panel, and across page navigations. ─────────
        history.Add(new ChatTurn { Role = "user", Text = message });
        history.Add(new ChatTurn { Role = "model", Text = reply });
        SaveHistory(history);

        var suggestions = matched.Select(p => new ProductSuggestion
        {
            Id = p.Id,
            Name = p.Name,
            Category = p.Category,
            Price = p.Price,
            OfferPrice = p.HasActiveOffer ? p.OfferPrice : null,
            HasOffer = p.HasActiveOffer,
            Unit = p.Unit,
            InStock = p.StockQuantity > 0,
            Image = p.PrimaryImage
        }).ToList();

        // debugReason is only ever sent back in Development so nothing about the
        // integration (keys, provider, error bodies) can leak in production.
        if (!_env.IsDevelopment()) debugReason = null;

        return Json(new { reply, products = suggestions, aiPowered, debugReason });
    }

    /// <summary>
    /// Explicitly starts a new conversation (clears session history). The
    /// existing conversation is otherwise never discarded on its own — opening/
    /// closing the panel or browsing other pages keeps it intact.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken]
    [EnableRateLimiting("ai")]
    public IActionResult Reset()
    {
        HttpContext.Session.Remove(HistorySessionKey);
        return Json(new { success = true });
    }

    /// <summary>
    /// Returns this session's conversation so far, so the chat panel's visible
    /// transcript can be rebuilt after a page navigation (the panel's DOM is
    /// re-created on every page load, but the underlying conversation — kept
    /// server-side — is not).
    /// </summary>
    [HttpGet]
    public IActionResult History()
    {
        var history = LoadHistory();
        return Json(new
        {
            turns = history.Select(t => new { role = t.Role, text = t.Text })
        });
    }

    private List<ChatTurn> LoadHistory()
    {
        var json = HttpContext.Session.GetString(HistorySessionKey);
        if (string.IsNullOrEmpty(json)) return new List<ChatTurn>();
        try
        {
            return JsonSerializer.Deserialize<List<ChatTurn>>(json) ?? new List<ChatTurn>();
        }
        catch (JsonException)
        {
            // Corrupt/old-shape session value — start clean rather than failing the request.
            return new List<ChatTurn>();
        }
    }

    private void SaveHistory(List<ChatTurn> history)
    {
        // Keep only the most recent turns so the session payload and the prompt
        // sent to Gemini both stay small and fast — older turns roll off, but the
        // rest of the conversation (and anything the person already learned from
        // it) still ages naturally rather than resetting abruptly.
        if (history.Count > MaxHistoryTurns)
            history = history.Skip(history.Count - MaxHistoryTurns).ToList();

        HttpContext.Session.SetString(HistorySessionKey, JsonSerializer.Serialize(history));
    }

    // ── Database retrieval — the single source of truth for every fact ──────
    private static (List<Product> matched, string reply) RetrieveFromDatabase(
        List<Product> all, List<string> categories, string lower)
    {
        // Very short names would match inside unrelated words, so they need 3+ letters.
        static bool Mentions(string text, string value) =>
            (value.Length >= 3 && text.Contains(value)) || (text.Length >= 3 && value.Contains(text));

        var nameMatches = all
            .Where(p => !string.IsNullOrWhiteSpace(p.Name) && Mentions(lower, p.Name.Trim().ToLower()))
            .ToList();

        var categoryMatch = categories.FirstOrDefault(c => Mentions(lower, c.Trim().ToLower()));

        bool asksOffers     = ContainsAny(lower, "عرض", "عروض", "خصم", "خصومات", "تخفيض", "offer");
        bool asksStock      = ContainsAny(lower, "متوفر", "مخزون", "موجود", "stock");
        bool asksCheapest   = ContainsAny(lower, "ارخص", "أرخص", "رخيص", "اقل سعر", "أقل سعر");
        bool asksExpensive  = ContainsAny(lower, "اغلى", "أغلى", "غالي");
        bool asksCategories = ContainsAny(lower, "تصنيف", "تصنيفات", "اقسام", "أقسام", "انواع", "أنواع");

        List<Product> matched;
        string reply;

        if (nameMatches.Count > 0)
        {
            matched = nameMatches.Take(5).ToList();
            var p = matched[0];
            reply = FormatSingleProduct(p);
            if (matched.Count > 1)
                reply += $" — ولقيت كمان {matched.Count - 1} منتج بأسماء قريبة 👇";
        }
        else if (asksCheapest || asksExpensive)
        {
            var pool = (string.IsNullOrEmpty(categoryMatch) ? all : all.Where(p => p.Category == categoryMatch))
                       .Where(p => p.StockQuantity > 0).ToList();
            if (pool.Count == 0)
            {
                matched = new List<Product>();
                reply = "معنديش منتجات متاحة حالياً تطابق طلبك 🙏";
            }
            else
            {
                matched = (asksCheapest ? pool.OrderBy(p => p.EffectivePrice) : pool.OrderByDescending(p => p.EffectivePrice))
                          .Take(3).ToList();
                reply = asksCheapest ? "أرخص المتاح دلوقتي 👇" : "أغلى المتاح دلوقتي 👇";
            }
        }
        else if (asksOffers)
        {
            matched = all.Where(p => p.HasActiveOffer).Take(6).ToList();
            reply = matched.Count > 0
                ? $"لقيت {matched.Count} عرض شغال دلوقتي 🔥"
                : "معلش، مفيش عروض شغالة حالياً — تابعنا قريباً!";
        }
        else if (!string.IsNullOrEmpty(categoryMatch))
        {
            var pool = all.Where(p => p.Category == categoryMatch).ToList();
            matched = pool.Take(6).ToList();
            reply = $"لقيت {pool.Count} منتج في تصنيف \"{categoryMatch}\" 👇";
        }
        else if (asksCategories)
        {
            matched = new List<Product>();
            reply = categories.Count > 0
                ? "التصنيفات المتاحة دلوقتي: " + string.Join("، ", categories)
                : "لسه مفيش تصنيفات مضافة.";
        }
        else if (asksStock)
        {
            matched = all.Where(p => p.StockQuantity > 0).Take(6).ToList();
            var inStock = all.Count(p => p.StockQuantity > 0);
            reply = $"عندنا {inStock} منتج متوفر من إجمالي {all.Count}. قولّي اسم فاكهة معينة وأأكدلك فوراً.";
        }
        else
        {
            var inStock = all.Count(p => p.StockQuantity > 0);
            var offersCount = all.Count(p => p.HasActiveOffer);
            reply = $"عندنا {all.Count} منتج ({inStock} متوفر حالياً"
                    + (offersCount > 0 ? $"، {offersCount} عليهم عرض 🔥" : "")
                    + $") في {categories.Count} تصنيف. اسألني عن اسم فاكهة أو تصنيف معيّن!";
            matched = all.Where(p => p.HasActiveOffer).Take(3).ToList();
            if (matched.Count == 0) matched = all.OrderByDescending(p => p.CreatedAt).Take(3).ToList();
        }

        return (matched, reply);
    }

    // ── Builds a compact, factual context block for the model to ground on ──
    private static string BuildGroundingContext(List<Product> all, List<string> categories, List<Product> matched)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"إجمالي المنتجات: {all.Count} | متوفر: {all.Count(p => p.StockQuantity > 0)} | عروض شغالة: {all.Count(p => p.HasActiveOffer)}");
        sb.AppendLine($"التصنيفات: {string.Join("، ", categories)}");

        var relevant = matched.Count > 0 ? matched : all.Take(8).ToList();
        sb.AppendLine("منتجات ذات صلة بسؤال العميل:");
        foreach (var p in relevant.Take(8))
        {
            var price = p.HasActiveOffer ? $"{p.OfferPrice:#,##0.##} ج (بدل {p.Price:#,##0.##} ج، عرض)" : $"{p.Price:#,##0.##} ج";
            var stock = p.StockQuantity > 0 ? $"متوفر ({p.StockQuantity:0.##} {p.Unit})" : "غير متوفر";
            sb.AppendLine($"- {p.Name} | تصنيف: {p.Category} | السعر: {price} / {p.Unit} | {stock}");
        }

        return sb.ToString();
    }

    private static bool ContainsAny(string text, params string[] words) => words.Any(text.Contains);

    private static string FormatSingleProduct(Product p)
    {
        var priceText = p.HasActiveOffer
            ? $"{p.OfferPrice:#,##0.##} ج بدل {p.Price:#,##0.##} ج 🔥"
            : $"{p.Price:#,##0.##} ج";
        var stockText = p.StockQuantity > 0 ? $"متوفر ({p.StockQuantity:0.##} {p.Unit})" : "نفد المخزون حالياً";
        return $"{p.Name} — {priceText} / {p.Unit}. {stockText}.";
    }
}
