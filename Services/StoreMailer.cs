using System.Net;
using System.Text;
using FruitStore.Infrastructure;
using FruitStore.Interfaces;
using FruitStore.Models;

namespace FruitStore.Services;

/// <summary>Writes the shop's emails and hands them to the queue. Never throws: an email must not break an order.</summary>
public class StoreMailer(
    IntegrationSettingsService integration, ISiteSettingsRepository siteSettings, IOrderRepository orders,
    EmailQueue queue, IConfiguration config, OrderAccess access, ILogger<StoreMailer> logger)
{
    private string SiteUrl => (config["Site:Url"] ?? "").TrimEnd('/');

    public Task OrderPlacedAsync(int orderId) => Safely(async account =>
    {
        if (await orders.GetByIdAsync(orderId) is not { } order) return;
        var details = Details(order);
        var wallet = order.PaymentMethod == PaymentMethod.Wallet;
        if (CustomerEmail(order) is { } to)
            await SendAsync(to, $"طلبك رقم {order.Id} وصلنا",
                wallet ? $"أهلاً {order.ShippingFullName}، وصلنا طلبك. حوّل {order.Total.Money()} ج وابعت صورة التحويل علشان نبدأ نجهّزه."
                       : $"أهلاً {order.ShippingFullName}، وصلنا طلبك وهنبدأ نجهّزه.",
                details, wallet ? ("بيانات التحويل", CustomerPath(order)) : order.UserId == null ? null : ("تابع طلبك", CustomerPath(order)));
        await SendAsync(account.NotifyEmail, $"طلب جديد رقم {order.Id}", $"طلب من {order.ShippingFullName}، تليفون {order.ShippingPhone}. {(wallet ? "الدفع بالتحويل، ولسه ما وصلش." : "الدفع عند الاستلام.")}", details,
            ("افتح الطلب", $"/Admin/OrderDetails/{order.Id}"));
    });

    public Task OrderStatusChangedAsync(int orderId) => Safely(async _ =>
    {
        if (await orders.GetByIdAsync(orderId) is not { } order || CustomerEmail(order) is not { } to) return;
        var text = order.Status switch
        {
            OrderStatus.Preparing => "بنجهّز طلبك دلوقتي.",
            OrderStatus.OutForDelivery => "طلبك خرج للتوصيل وفي الطريق ليك.",
            OrderStatus.ReadyForPickup => "طلبك جاهز، تقدر تيجي تستلمه من المحل.",
            OrderStatus.Completed => "طلبك اتسلّم. شكراً إنك اشتريت مننا، وبالهنا والشفا.",
            OrderStatus.Cancelled => "طلبك اتلغى. لو ده حصل من غير ما تطلب، ابعتلنا من صفحة التواصل."
                + (order.IsRefundDue ? " المبلغ اللي حوّلته هيرجعلك." : ""),
            _ => null
        };
        if (text != null)
            await SendAsync(to, $"تحديث طلبك رقم {order.Id}", $"أهلاً {order.ShippingFullName}، {text}", "",
                order.UserId == null ? null : ("تفاصيل الطلب", $"/Account/OrderDetails/{order.Id}"));
    });

    public Task PaymentSubmittedAsync(int orderId) => Safely(async account =>
    {
        if (await orders.GetByIdAsync(orderId) is not { } order) return;
        await SendAsync(account.NotifyEmail, $"تحويل محتاج مراجعة، طلب {order.Id}",
            $"{order.ShippingFullName} بيقول إنه حوّل {order.Total.Money()} ج من {order.PaymentSender}. اتأكد إن المبلغ وصل المحفظة قبل ما تأكّد.", "",
            ("راجع التحويل", $"/Admin/OrderDetails/{order.Id}"));
    });

    public Task PaymentDecidedAsync(int orderId) => Safely(async _ =>
    {
        if (await orders.GetByIdAsync(orderId) is not { } order || CustomerEmail(order) is not { } to) return;
        var text = order.PaymentStatus switch
        {
            PaymentStatus.Confirmed when order.IsRefundDue => "وصلنا تحويلك، والطلب ملغي، فالمبلغ هيرجعلك.",
            PaymentStatus.Confirmed => "وصلنا تحويلك، وهنبدأ نجهّز طلبك.",
            PaymentStatus.Rejected => $"ما قدرناش نتأكد من التحويل.{(order.PaymentRejectReason == null ? "" : $" السبب: {order.PaymentRejectReason}.")} راجع البيانات وابعت الصورة تاني.",
            PaymentStatus.Refunded => $"رجّعنالك {order.Total.Money()} ج.",
            _ => null
        };
        if (text != null)
            await SendAsync(to, $"الدفع لطلبك رقم {order.Id}", $"أهلاً {order.ShippingFullName}، {text}", "", ("تفاصيل الطلب", CustomerPath(order)));
    });

    public Task GameWonAsync(string email, string name, int rank, string? prize) => Safely(async _ =>
        await SendAsync(email, $"مبروك! إنت رقم {rank} في الفكهاني الشاطر",
            $"أهلاً {name}، كسبت المركز {rank} الأسبوع ده." + (prize == null ? "" : $" جايزتك: {prize}. هتتحسب لوحدها وانت بتأكد الطلب بحسابك."), "", ("اطلب دلوقتي", "/Products")));

    public Task SupportReceivedAsync(SupportMessage m) => Safely(async account =>
    {
        // The sender's own words are left out: anyone can type someone else's address in the form.
        if (!string.IsNullOrWhiteSpace(m.Email))
            await SendAsync(m.Email, $"رسالتك رقم {m.Id} وصلتنا", "شكراً إنك تواصلت معانا. هنراجع رسالتك ونرد عليك هنا.", "", null);
        await SendAsync(account.NotifyEmail, $"{m.Type.Arabic()} من {m.Name}", $"{m.Name} بعت {m.Type.Arabic()}. {m.Phone} {m.Email}", Quote(m.Message),
            ("افتح الرسالة ورُد", $"/Admin/Support/Details/{m.Id}"), m.Email);
    });

    public Task SupportRepliedAsync(SupportMessage m) => Safely(async _ =>
    {
        if (!string.IsNullOrWhiteSpace(m.Email))
            await SendAsync(m.Email, $"رد على رسالتك رقم {m.Id}", $"أهلاً {m.Name}، ده ردنا على رسالتك:", Quote(m.Reply ?? ""), null);
    });

    /// <summary>Sends a test straight away. Returns what went wrong, or null.</summary>
    public async Task<string?> SendTestAsync(CancellationToken ct)
    {
        if (await integration.GetSmtpAsync(evenIfDisabled: true) is not { } account) return "احفظ الإيميل والباسورد الأول.";
        try
        {
            var html = await PageAsync("رسالة تجربة", "إعدادات الإيميل شغّالة، والموقع بقى يقدر يبعت رسايل.", "", null);
            await SmtpSender.SendAsync(account, new EmailMessage(account.NotifyEmail, "رسالة تجربة", html), ct);
            await integration.RecordEmailResultAsync(null);
            return null;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "The test email failed");
            var error = SmtpSender.Explain(ex);
            await integration.RecordEmailResultAsync(error);
            return error;
        }
    }

    private string CustomerPath(Order o) => o.UserId != null
        ? $"/Account/OrderDetails/{o.Id}"
        : $"/Checkout/Confirmation?orderId={o.Id}&k={access.Key(o.Id)}";

    private static string? CustomerEmail(Order o)
    {
        var email = string.IsNullOrWhiteSpace(o.GuestEmail) ? o.User?.Email : o.GuestEmail;
        return string.IsNullOrWhiteSpace(email) ? null : email;
    }

    private async Task Safely(Func<SmtpAccount, Task> write)
    {
        try
        {
            if (await integration.GetSmtpAsync() is { } account) await write(account);
        }
        catch (Exception ex) { logger.LogError(ex, "Preparing an email failed"); }
    }

    private async Task SendAsync(string to, string subject, string intro, string bodyHtml, (string Text, string Path)? button, string? replyTo = null) =>
        queue.Enqueue(new EmailMessage(to, subject, await PageAsync(subject, intro, bodyHtml, button), replyTo));

    private static string E(string? s) => WebUtility.HtmlEncode(s ?? "");

    private static string Quote(string text) =>
        $"<div style=\"background:#f6f5f1;border-radius:14px;padding:16px;line-height:1.8\">{E(text).Replace("\n", "<br>")}</div>";

    private static string Details(Order o)
    {
        var sb = new StringBuilder("<table width=\"100%\" cellspacing=\"0\" cellpadding=\"8\" style=\"border-collapse:collapse\">");
        void Row(string a, string b, string style = "") =>
            sb.Append($"<tr style=\"border-top:1px solid #e6e2db;{style}\"><td align=\"right\">{E(a)}</td><td align=\"left\" style=\"white-space:nowrap\">{E(b)}</td></tr>");
        foreach (var i in o.Items) Row($"{i.ProductName} × {i.Quantity:0.###} {i.Product?.Unit}", $"{i.LineTotal.Money()} ج");
        if (o.WelcomeDiscountAmount > 0) Row("خصم أول طلب", $"-{o.WelcomeDiscountAmount.Money()} ج");
        Row(o.DeliveryType == DeliveryType.Pickup ? "الاستلام من المحل" : "التوصيل", $"{(o.ShippingFee - o.DiscountAmount).Money()} ج");
        Row("الإجمالي", $"{o.Total.Money()} ج", "font-weight:bold;");
        return sb.Append("</table>").ToString();
    }

    private async Task<string> PageAsync(string title, string intro, string bodyHtml, (string Text, string Path)? button)
    {
        var name = (await siteSettings.GetAsync()).SiteName;
        var action = button is { } b && SiteUrl.Length > 0
            ? $"<p style=\"margin:24px 0 0\"><a href=\"{E(SiteUrl + b.Path)}\" style=\"background:#c04c18;color:#fff;text-decoration:none;border-radius:99px;padding:12px 26px;font-weight:bold;display:inline-block\">{E(b.Text)}</a></p>" : "";
        return $"""
            <!DOCTYPE html><html lang="ar" dir="rtl"><body style="margin:0;background:#f6f5f1;font-family:Tahoma,Arial,sans-serif;color:#26221f">
            <table width="100%" cellpadding="0" cellspacing="0"><tr><td align="center" style="padding:24px 12px">
            <table dir="rtl" width="100%" cellpadding="0" cellspacing="0" style="max-width:560px;background:#fff;border-radius:20px"><tr><td align="right" style="padding:28px">
            <div style="color:#c04c18;font-weight:bold;font-size:20px">{E(name)}</div>
            <h1 style="font-size:22px;margin:18px 0 8px">{E(title)}</h1><p style="line-height:1.8;margin:0 0 18px">{E(intro)}</p>{bodyHtml}{action}
            </td></tr></table></td></tr></table></body></html>
            """;
    }
}
