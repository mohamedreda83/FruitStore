namespace FruitStore.Models;

/// <summary>
/// The kind of event an <see cref="AdminNotification"/> represents. Drives the
/// icon/color shown in the admin bell dropdown — see admin-notifications.js.
/// </summary>
public enum AdminNotificationType
{
    NewOrder = 0,
    NewUser = 1,
    UserSideError = 2,
    OrderFailed = 3,
    SupportMessage = 4,
    Payment = 5,
    Game = 6
}

/// <summary>
/// A notification raised for the Admin role: persisted here so it survives a
/// page reload / shows up for an admin who wasn't online, and pushed live over
/// SignalR (see Hubs/AdminNotificationHub.cs) to any admin currently connected.
/// </summary>
public class AdminNotification
{
    public int Id { get; set; }

    public AdminNotificationType Type { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    /// <summary>Relative URL the bell dropdown links to when clicked (e.g. the order's details page). Optional.</summary>
    public string? Url { get; set; }

    public bool IsRead { get; set; } = false;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
