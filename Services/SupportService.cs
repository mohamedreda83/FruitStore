using FruitStore.Data;
using FruitStore.Infrastructure;
using FruitStore.Interfaces;
using FruitStore.Models;
using FruitStore.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Services;

/// <summary>Questions and complaints: used by the shop's page, the admin panel and the admin app.</summary>
public class SupportService(AppDbContext db, IAdminNotificationService notifier, StoreMailer mailer)
{
    public async Task<SupportMessage> CreateAsync(SupportFormViewModel form, string? userId)
    {
        var message = new SupportMessage
        {
            Type = form.Type, UserId = userId, OrderId = form.OrderId,
            Name = form.Name.Trim(), Phone = Clean(form.Phone), Email = Clean(form.Email), Message = form.Message.Trim()
        };
        db.SupportMessages.Add(message);
        await db.SaveChangesAsync();
        await notifier.NotifyAsync(AdminNotificationType.SupportMessage, $"{message.Type.Arabic()} من عميل",
            $"{message.Name}: {(message.Message.Length > 120 ? message.Message[..120] + "..." : message.Message)}", $"/Admin/Support/Details/{message.Id}");
        await mailer.SupportReceivedAsync(message);
        return message;
    }

    public IQueryable<SupportMessage> Query(SupportStatus? status) =>
        db.SupportMessages.AsNoTracking().Where(m => status == null || m.Status == status)
            .OrderBy(m => m.Status == SupportStatus.New ? 0 : 1).ThenByDescending(m => m.CreatedAt);

    public Task<List<SupportMessage>> ForUserAsync(string userId) =>
        db.SupportMessages.AsNoTracking().Where(m => m.UserId == userId).OrderByDescending(m => m.CreatedAt).Take(20).ToListAsync();

    public Task<int> NewCountAsync() => db.SupportMessages.CountAsync(m => m.Status == SupportStatus.New);

    public async Task<SupportMessage?> GetAsync(int id) => await db.SupportMessages.FindAsync(id);

    public async Task ReplyAsync(SupportMessage message, string reply)
    {
        (message.Reply, message.RepliedAt, message.Status) = (reply.Trim(), DateTime.UtcNow, SupportStatus.Replied);
        await db.SaveChangesAsync();
        await mailer.SupportRepliedAsync(message);
    }

    public Task CloseAsync(SupportMessage message)
    {
        message.Status = SupportStatus.Closed;
        return db.SaveChangesAsync();
    }

    /// <summary>Opens WhatsApp with the reply already typed, for a customer who left only a phone number.</summary>
    public static string? WhatsAppUrl(SupportMessage m)
    {
        var digits = new string((m.Phone ?? "").Where(char.IsAsciiDigit).ToArray());
        if (digits.Length == 11 && digits.StartsWith("01")) digits = "2" + digits;
        return digits.Length < 11 ? null
            : $"https://wa.me/{digits}?text={Uri.EscapeDataString(m.Reply ?? $"أهلاً {m.Name}، بخصوص رسالتك لينا:")}";
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
