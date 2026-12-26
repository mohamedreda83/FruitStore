using System.Text;
using System.Text.RegularExpressions;
using FruitStore.Interfaces;
using FruitStore.Models;

namespace FruitStore.Services;

/// <summary>
/// See <see cref="IWhatsAppMessageService"/>. Uses only the free wa.me deep-link
/// format — https://wa.me/{countryCode+number}?text={urlEncodedMessage} — which
/// opens WhatsApp (app or web) with the chat and message pre-filled. Nothing is
/// ever sent automatically; the admin must press Send inside WhatsApp themselves.
/// No WhatsApp Business API, Cloud API, Twilio, or any paid service is used.
/// </summary>
public class WhatsAppMessageService : IWhatsAppMessageService
{
    // Egyptian mobile numbers: 11 local digits starting with 01, second digit
    // one of 0/1/2/5 (the four active Egyptian carrier prefixes 010/011/012/015).
    private static readonly Regex LocalEgyptianMobile = new(@"^01[0125]\d{8}$", RegexOptions.Compiled);

    // Already-international form: country code 20 + the same 10-digit mobile
    // body (i.e. the local number with its leading 0 dropped).
    private static readonly Regex InternationalEgyptianMobile = new(@"^20(1[0125]\d{8})$", RegexOptions.Compiled);

    // Emoji used in the WhatsApp message, written as explicit UTF-16 escape
    // sequences rather than literal characters in the source. This file (like
    // the rest of the project) has no BOM, and some Windows-hosted build/deploy
    // pipelines mis-detect BOM-less UTF-8 source and silently corrupt any
    // literal multi-byte character (Arabic text rendered fine because it's
    // still on the Basic Multilingual Plane in some codepages, but the 4-byte
    // "astral" emoji below turned into "�"). \u-escapes are plain ASCII in the
    // source, so the compiler resolves them to the exact codepoint no matter
    // how the file itself gets read.
    private const string EmojiPackage    = "\U0001F4E6"; // 📦
    private const string EmojiStar       = "\U0001F31F"; // 🌟
    private const string EmojiClipboard  = "\U0001F4CB"; // 📋
    private const string EmojiMoneyBag   = "\U0001F4B0"; // 💰
    private const string EmojiPin        = "\U0001F4CD"; // 📍
    private const string EmojiHeart      = "\u2764\uFE0F"; // ❤️

    public string? NormalizePhoneForWhatsApp(string? rawPhone)
    {
        if (string.IsNullOrWhiteSpace(rawPhone)) return null;

        // Strip everything except digits and a leading '+' (spaces, dashes,
        // parentheses, RTL marks, etc. are all things a phone field can pick up).
        var trimmed = rawPhone.Trim();
        bool hadPlus = trimmed.StartsWith("+");
        var digitsOnly = new string(trimmed.Where(char.IsDigit).ToArray());
        if (digitsOnly.Length == 0) return null;

        // "00" is the international dialing prefix some people type instead of "+".
        if (!hadPlus && digitsOnly.StartsWith("00"))
            digitsOnly = digitsOnly[2..];

        // Case 1: local Egyptian format, e.g. "01012345678".
        if (LocalEgyptianMobile.IsMatch(digitsOnly))
            return "20" + digitsOnly[1..]; // drop the leading 0, prefix country code

        // Case 2: already has the Egyptian country code, e.g. "201012345678"
        // (with or without the "+" the person typed).
        if (InternationalEgyptianMobile.IsMatch(digitsOnly))
            return digitsOnly;

        // Anything else (too short, too long, wrong prefix, foreign number we
        // can't confidently normalize) is treated as invalid — the caller shows
        // the admin a clear message rather than opening WhatsApp with a guess.
        return null;
    }

    public string BuildReadyForPickupMessage(Order order)
    {
        var customerName = !string.IsNullOrWhiteSpace(order.ShippingFullName)
            ? order.ShippingFullName
            : (order.User != null ? $"{order.User.FirstName} {order.User.LastName}".Trim() : null);

        var productLines = order.Items
            .Select(i => $"{i.ProductName} ({i.Quantity.ToString("0.##")} {i.Product?.Unit ?? "قطعة"})")
            .ToList();
        var productNames = productLines.Count > 0 ? string.Join("، ", productLines) : "—";
        var totalQuantity = order.Items.Sum(i => i.Quantity);

        var sb = new StringBuilder();
        sb.AppendLine("━━━━━━━━━━━━━━━━━━");
        sb.AppendLine($"{EmojiPackage} طلبك جاهز للاستلام {EmojiPackage}");
        sb.AppendLine("━━━━━━━━━━━━━━━━━━");
        sb.AppendLine(!string.IsNullOrWhiteSpace(customerName) ? $"عميلنا العزيز {customerName}، {EmojiStar}" : $"عميلنا العزيز، {EmojiStar}");
        sb.AppendLine("نود إعلامك بأن الطلب الخاص بك أصبح جاهزًا الآن للاستلام.");
        sb.AppendLine($"{EmojiClipboard} تفاصيل الطلب:");
        sb.AppendLine($"• رقم الطلب: #{order.Id}");
        sb.AppendLine($"• المنتجات: {productNames}");
        sb.AppendLine($"• الكمية: {totalQuantity.ToString("0.##")}");
        sb.AppendLine($"{EmojiMoneyBag} إجمالي السعر: {order.Total.ToString("N0")} جنيه");
        sb.AppendLine($"{EmojiPin} حالة الطلب: جاهز للاستلام");
        sb.AppendLine("يرجى التوجه في أقرب وقت لاستلام الطلب.");
        sb.AppendLine($"شكرًا لاختيارك لنا {EmojiHeart}");
        sb.Append("━━━━━━━━━━━━━━━━━━");

        return sb.ToString();
    }

    public (string? Url, string? FailReason) BuildReadyForPickupWhatsAppUrl(Order order)
    {
        var phone = NormalizePhoneForWhatsApp(order.ShippingPhone);
        if (phone == null)
            return (null, "لا يوجد رقم هاتف صحيح لهذا العميل — لا يمكن فتح واتساب. يرجى مراجعة رقم الهاتف في بيانات الطلب.");

        var message = BuildReadyForPickupMessage(order);

        // wa.me requires the message text to be percent-encoded exactly like any
        // other URL query value — Uri.EscapeDataString handles Arabic (UTF-8) and
        // the emoji/line-breaks in the message correctly.
        var encodedMessage = Uri.EscapeDataString(message);
        var url = $"https://wa.me/{phone}?text={encodedMessage}";

        return (url, null);
    }
}
