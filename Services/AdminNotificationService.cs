using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using FruitStore.Data;
using FruitStore.Hubs;
using FruitStore.Interfaces;
using FruitStore.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Services;

public class AdminNotificationService : IAdminNotificationService
{
    private readonly AppDbContext _context;
    private readonly IHubContext<AdminNotificationHub> _hub;
    private readonly ILogger<AdminNotificationService> _logger;

    public AdminNotificationService(
        AppDbContext context,
        IHubContext<AdminNotificationHub> hub,
        ILogger<AdminNotificationService> logger)
    {
        _context = context;
        _hub = hub;
        _logger = logger;
    }

    public async Task NotifyAsync(AdminNotificationType type, string title, string message, string? url = null)
    {
        var notification = new AdminNotification
        {
            Type = type,
            Title = title,
            Message = message,
            Url = url,
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        };

        try
        {
            _context.AdminNotifications.Add(notification);
            await _context.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            // Never let a notification failure break the real request (an order,
            // a registration, ...) that triggered it — just log and move on.
            _logger.LogError(ex, "Failed to persist admin notification: {Title}", title);
            return;
        }

        try
        {
            await _hub.Clients.Group(AdminNotificationHub.AdminsGroup).SendAsync("ReceiveNotification", new
            {
                id = notification.Id,
                type = notification.Type.ToString(),
                title = notification.Title,
                message = notification.Message,
                url = notification.Url,
                createdAt = notification.CreatedAt,
                isRead = notification.IsRead
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to push admin notification over SignalR: {Title}", title);
        }

        // ===== FCM: إشعار لأجهزة الأدمن حتى لو التطبيق مقفول =====
        try
        {
            if (FirebaseApp.DefaultInstance != null)
            {
                var tokens = await (
                    from d in _context.AdminDevices
                    join ur in _context.UserRoles on d.UserId equals ur.UserId
                    join r in _context.Roles on ur.RoleId equals r.Id
                    where r.Name == "Admin"
                    select d.Token).Distinct().ToListAsync();

                if (tokens.Count > 0)
                {
                    var msg = new MulticastMessage
                    {
                        Tokens = tokens,
                        Notification = new FirebaseAdmin.Messaging.Notification { Title = title, Body = message },
                        Android = new AndroidConfig
                        {
                            Priority = FirebaseAdmin.Messaging.Priority.High,
                            Notification = new AndroidNotification
                            {
                                ChannelId = "admin_events",
                                // Without this the phone shows the "zero" date (0001/01/03) on the notification.
                                EventTimestamp = DateTime.UtcNow
                            }
                        },
                        Data = new Dictionary<string, string>
                        {
                            ["type"] = notification.Type.ToString(),
                            ["id"] = notification.Id.ToString(),
                            ["url"] = url ?? "" // lets the app open the order when the notification is tapped
                        }
                    };

                    var res = await FirebaseMessaging.DefaultInstance.SendEachForMulticastAsync(msg);

                    // نظّف التوكنات الميتة (تطبيق اتمسح مثلاً)
                    var dead = new List<string>();
                    for (var i = 0; i < res.Responses.Count; i++)
                    {
                        if (!res.Responses[i].IsSuccess &&
                            res.Responses[i].Exception?.MessagingErrorCode == MessagingErrorCode.Unregistered)
                            dead.Add(tokens[i]);
                    }
                    if (dead.Count > 0)
                        await _context.AdminDevices.Where(x => dead.Contains(x.Token)).ExecuteDeleteAsync();
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send FCM push: {Title}", title);
        }
    }

    public async Task<List<AdminNotification>> GetRecentAsync(int count = 20)
    {
        return await _context.AdminNotifications
            .OrderByDescending(n => n.CreatedAt)
            .Take(count)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<int> GetUnreadCountAsync()
    {
        return await _context.AdminNotifications.CountAsync(n => !n.IsRead);
    }

    public async Task MarkAsReadAsync(int id)
    {
        var notification = await _context.AdminNotifications.FindAsync(id);
        if (notification == null || notification.IsRead) return;

        notification.IsRead = true;
        await _context.SaveChangesAsync();
    }

    public async Task MarkAllAsReadAsync()
    {
        await _context.AdminNotifications
            .Where(n => !n.IsRead)
            .ExecuteUpdateAsync(setters => setters.SetProperty(n => n.IsRead, true));
    }
}