using System.Text.RegularExpressions;
using FruitStore.Api.Dtos;
using FruitStore.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace FruitStore.Api.Controllers;

/// <summary>The same notifications as the bell on the website's admin panel.</summary>
[Route("api/admin/notifications")]
public partial class AdminNotificationsController(IAdminNotificationService notifier) : AdminApiControllerBase
{
    [GeneratedRegex(@"/OrderDetails/(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex OrderUrl();

    [GeneratedRegex(@"/Support/Details/(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex SupportUrl();

    [HttpGet]
    public async Task<ActionResult<NotificationListDto>> List([FromQuery] int count = 50)
    {
        var items = await notifier.GetRecentAsync(Math.Clamp(count, 1, 100));
        return new NotificationListDto(await notifier.GetUnreadCountAsync(), items.Select(n =>
        {
            var order = OrderUrl().Match(n.Url ?? string.Empty);
            var support = SupportUrl().Match(n.Url ?? string.Empty);
            return new NotificationDto(n.Id, n.Type.ToString(), n.Title, n.Message,
                order.Success ? int.Parse(order.Groups[1].Value) : null, n.CreatedAt.AsUtc(), n.IsRead,
                support.Success ? int.Parse(support.Groups[1].Value) : null);
        }).ToList());
    }

    [HttpPost("{id:int}/read")]
    public async Task<IActionResult> Read(int id)
    {
        await notifier.MarkAsReadAsync(id);
        return NoContent();
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> ReadAll()
    {
        await notifier.MarkAllAsReadAsync();
        return NoContent();
    }
}
