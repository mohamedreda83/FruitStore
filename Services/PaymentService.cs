using FruitStore.Data;
using FruitStore.Infrastructure;
using FruitStore.Interfaces;
using FruitStore.Models;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

namespace FruitStore.Services;

public enum PaymentDecision
{
    Confirm,
    Reject,
    /// <summary>The customer pays on delivery instead.</summary>
    Cash,
    Refunded
}

/// <summary>A signed link lets a customer without an account come back to their own order, and only that one.</summary>
public class OrderAccess(IDataProtectionProvider protection)
{
    private readonly ITimeLimitedDataProtector _keys =
        protection.CreateProtector("FruitStore.GuestOrder.v1").ToTimeLimitedDataProtector();

    public string Key(int orderId) => _keys.Protect(orderId.ToString(), TimeSpan.FromDays(30));

    public bool IsValid(int orderId, string? key)
    {
        if (string.IsNullOrEmpty(key)) return false;
        try { return _keys.Unprotect(key) == orderId.ToString(); }
        catch (CryptographicException) { return false; }
    }
}

/// <summary>
/// Paying by transfer to the shop's own wallet: the customer sends proof, an admin checks the wallet and decides.
/// Every change names the states it may start from inside the UPDATE itself, so two people can't decide at once.
/// </summary>
public class PaymentService(
    AppDbContext db, ImageService images, IAdminNotificationService notifier, StoreMailer mailer)
{
    /// <summary>Returns what is wrong, or null.</summary>
    public async Task<string?> SubmitProofAsync(Order order, string? sender, IFormFile? screenshot)
    {
        sender = sender?.Trim();
        if (sender is not { Length: >= 3 and <= 100 }) return "اكتب الرقم أو عنوان إنستاباي اللي حوّلت منه.";
        if (!order.CanSubmitPayment) return "مش محتاجين صورة تحويل للطلب ده دلوقتي.";

        var file = await images.SavePrivateAsync(screenshot);
        if (file == null) return "ارفع صورة التحويل، JPG أو PNG أو WebP، لحد 5 ميجابايت.";

        var rows = await db.Orders
            .Where(o => o.Id == order.Id && o.Status != OrderStatus.Cancelled && o.PaymentMethod == PaymentMethod.Wallet &&
                        (o.PaymentStatus == PaymentStatus.AwaitingTransfer || o.PaymentStatus == PaymentStatus.Rejected))
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.PaymentStatus, PaymentStatus.AwaitingReview)
                .SetProperty(o => o.PaymentSender, sender)
                .SetProperty(o => o.PaymentProofFile, file)
                .SetProperty(o => o.PaymentRejectReason, (string?)null)
                .SetProperty(o => o.PaymentSubmittedAt, DateTime.UtcNow));
        if (rows == 0)
        {
            images.DeletePrivate(file);
            return "حالة الطلب اتغيّرت. حدّث الصفحة.";
        }

        images.DeletePrivate(order.PaymentProofFile); // the picture this one replaces
        await notifier.NotifyAsync(AdminNotificationType.Payment, "تحويل محتاج مراجعة",
            $"طلب #{order.Id}: {order.ShippingFullName} حوّل {order.Total.Money()} ج من {sender}. راجع المحفظة وأكّد.",
            $"/Admin/OrderDetails/{order.Id}");
        await mailer.PaymentSubmittedAsync(order.Id);
        return null;
    }

    /// <summary>False when the payment is not in a state that allows the decision.</summary>
    public async Task<bool> DecideAsync(int orderId, PaymentDecision decision, string? reason, string? admin)
    {
        var q = db.Orders.Where(o => o.Id == orderId && o.PaymentMethod == PaymentMethod.Wallet);
        var now = DateTime.UtcNow;
        reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (reason is { Length: > 200 }) reason = reason[..200];

        var rows = decision switch
        {
            // Also without a screenshot: the shop may see the money before the customer sends one.
            PaymentDecision.Confirm => await q
                .Where(o => o.PaymentStatus == PaymentStatus.AwaitingReview || o.PaymentStatus == PaymentStatus.AwaitingTransfer ||
                            o.PaymentStatus == PaymentStatus.Rejected)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.PaymentStatus, PaymentStatus.Confirmed)
                    .SetProperty(o => o.PaymentRejectReason, (string?)null)
                    .SetProperty(o => o.PaymentReviewedAt, now).SetProperty(o => o.PaymentReviewedBy, admin)),
            PaymentDecision.Reject => await q.Where(o => o.PaymentStatus == PaymentStatus.AwaitingReview)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.PaymentStatus, PaymentStatus.Rejected)
                    .SetProperty(o => o.PaymentRejectReason, reason)
                    .SetProperty(o => o.PaymentReviewedAt, now).SetProperty(o => o.PaymentReviewedBy, admin)),
            PaymentDecision.Cash => await q
                .Where(o => o.Status != OrderStatus.Cancelled &&
                            (o.PaymentStatus == PaymentStatus.AwaitingTransfer || o.PaymentStatus == PaymentStatus.Rejected))
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.PaymentMethod, PaymentMethod.Cash)
                    .SetProperty(o => o.PaymentStatus, PaymentStatus.None)),
            PaymentDecision.Refunded => await q
                .Where(o => o.Status == OrderStatus.Cancelled && o.PaymentStatus == PaymentStatus.Confirmed)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.PaymentStatus, PaymentStatus.Refunded)
                    .SetProperty(o => o.PaymentReviewedAt, now).SetProperty(o => o.PaymentReviewedBy, admin)),
            _ => 0
        };
        if (rows == 0) return false;

        // ExecuteUpdate bypasses the change tracker; refresh a copy loaded earlier in the request.
        if (db.Orders.Local.FirstOrDefault(o => o.Id == orderId) is { } tracked) await db.Entry(tracked).ReloadAsync();
        if (decision != PaymentDecision.Cash) await mailer.PaymentDecidedAsync(orderId);
        return true;
    }

    /// <summary>A customer cancelled: if money was sent, the shop has something to return.</summary>
    public async Task<bool> WarnIfRefundDueAsync(Order order)
    {
        if (order.PaymentStatus is not (PaymentStatus.Confirmed or PaymentStatus.AwaitingReview)) return false;
        await notifier.NotifyAsync(AdminNotificationType.Payment, "طلب ملغي ومتحوّل فلوسه",
            $"العميل لغى طلب #{order.Id} بعد ما حوّل {order.Total.Money()} ج من {order.PaymentSender}. راجع التحويل ورجّع المبلغ.",
            $"/Admin/OrderDetails/{order.Id}");
        return true;
    }
}
