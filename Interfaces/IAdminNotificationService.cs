using FruitStore.Models;

namespace FruitStore.Interfaces;

/// <summary>
/// Creates an admin notification, persists it, and pushes it live to every
/// connected admin over SignalR. Call this from anywhere a "the admin needs
/// to know about this" moment happens (new order, new user, an error on a
/// customer-facing page, etc.) — one call does both the DB write and the push.
/// </summary>
public interface IAdminNotificationService
{
    Task NotifyAsync(AdminNotificationType type, string title, string message, string? url = null);

    Task<List<AdminNotification>> GetRecentAsync(int count = 20);

    Task<int> GetUnreadCountAsync();

    Task MarkAsReadAsync(int id);

    Task MarkAllAsReadAsync();
}
