using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace FruitStore.Hubs;

/// <summary>
/// Real-time channel for the admin dashboard. Only users in the "Admin" role
/// can connect. Accepts BOTH the website's auth cookie (Identity.Application) and
/// the JWT used by the Flutter admin app (sent as ?access_token= — see Program.cs).
/// Every connected admin is placed in the "Admins" SignalR group, which is
/// what AdminNotificationService.PushAsync broadcasts to.
/// </summary>
[Authorize(AuthenticationSchemes = "Identity.Application,Bearer", Roles = "Admin")]
public class AdminNotificationHub : Hub
{
    public const string AdminsGroup = "Admins";

    public override async Task OnConnectedAsync()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, AdminsGroup);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, AdminsGroup);
        await base.OnDisconnectedAsync(exception);
    }
}
