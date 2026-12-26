using FirebaseAdmin;
using FruitStore.Data;
using FruitStore.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Api.Controllers;

/// <summary>Registers / removes the phone's FCM token so the server can push order notifications to it.</summary>
[Route("api/admin/devices")]
public class AdminDevicesController : AdminApiControllerBase
{
    private const int MaxTokenLength = 450;
    private readonly AppDbContext _db;

    public AdminDevicesController(AppDbContext db) => _db = db;

    public record DeviceRequest(string? Token);

    /// <summary>Quick health check: did Firebase initialise on this server, and how many phones are registered?</summary>
    [HttpGet("status")]
    public async Task<ActionResult<object>> Status() => new
    {
        firebaseReady = FirebaseApp.DefaultInstance != null,
        devicesCount = await _db.AdminDevices.CountAsync()
    };

    [HttpPost]
    public async Task<IActionResult> Register([FromBody] DeviceRequest request)
    {
        var token = request.Token?.Trim();
        if (string.IsNullOrEmpty(token) || token.Length > MaxTokenLength)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "التوكن غير صالح.");

        var userId = CurrentUserId ?? string.Empty;
        var device = await _db.AdminDevices.FirstOrDefaultAsync(d => d.Token == token);
        if (device == null)
            _db.AdminDevices.Add(new AdminDevice { Token = token, UserId = userId });
        else
            device.UserId = userId;

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Two requests registered the same token at once — the unique index kept it single, which is fine.
        }
        return NoContent();
    }

    [HttpDelete]
    public async Task<IActionResult> Unregister([FromBody] DeviceRequest request)
    {
        var token = request.Token?.Trim();
        if (!string.IsNullOrEmpty(token))
            await _db.AdminDevices.Where(d => d.Token == token).ExecuteDeleteAsync();
        return NoContent();
    }
}
