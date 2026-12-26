using System.ComponentModel.DataAnnotations;

namespace FruitStore.Models;

/// <summary>
/// The protected half of the settings: the settings password, the email account and the AI key.
/// Kept apart from <see cref="SiteSettings"/>, which every page loads and shows. One row.
/// The two secrets are stored encrypted (see Services/IntegrationSettingsService.cs).
/// </summary>
public class IntegrationSettings
{
    public int Id { get; set; }

    [MaxLength(200)] public string? SettingsPasswordHash { get; set; }

    public bool EmailEnabled { get; set; }
    [MaxLength(200)] public string SmtpHost { get; set; } = "smtp.gmail.com";
    public int SmtpPort { get; set; } = 587;
    [MaxLength(200)] public string? SmtpUser { get; set; }
    [MaxLength(1000)] public string? SmtpPasswordEncrypted { get; set; }
    [MaxLength(100)] public string? SenderName { get; set; }
    /// <summary>Where new orders and complaints are announced. Empty = the sending account itself.</summary>
    [MaxLength(200)] public string? NotifyEmail { get; set; }

    public DateTime? LastEmailSentAt { get; set; }
    public DateTime? LastEmailErrorAt { get; set; }
    [MaxLength(500)] public string? LastEmailError { get; set; }

    [MaxLength(1000)] public string? AiApiKeyEncrypted { get; set; }
    [MaxLength(100)] public string? AiModel { get; set; }
}
