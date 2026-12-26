using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Models;

/// <summary>
/// A phone that signed into the Flutter admin app and can receive FCM push notifications
/// (new orders, etc.) even when the app is closed. One row per FCM token.
/// </summary>
[Index(nameof(Token), IsUnique = true)]
public class AdminDevice
{
    public int Id { get; set; }

    [Required, MaxLength(450)]
    public string Token { get; set; } = string.Empty;

    [Required, MaxLength(450)]
    public string UserId { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
