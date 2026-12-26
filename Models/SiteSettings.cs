using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FruitStore.Models;

public class SiteSettings
{
    public int Id { get; set; }

    [Required, MaxLength(200)]
    public string SiteName { get; set; } = "فكهاني العبد";

    [MaxLength(500)]
    public string Slogan { get; set; } = "فاكهة طازة مختارة بعناية كل يوم";

    [MaxLength(500)]
    public string? LogoPath { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal ShippingFee { get; set; } = 20.00m;

    public bool WelcomeDiscountEnabled { get; set; } = true;

    [Column(TypeName = "decimal(5,2)")]
    public decimal WelcomeDiscountPercent { get; set; } = 10m;

    // ── Free-delivery promotional period ────────────────────────────────
    // When enabled, delivery is free for everyone, any number of times, for
    // as long as "now" falls within [FreeDeliveryStartUtc, FreeDeliveryEndUtc].
    // This is separate from coupons — it's a site-wide window the admin can
    // turn on (e.g. "free delivery for the first week of launch").
    public bool      FreeDeliveryEnabled  { get; set; } = false;
    public DateTime? FreeDeliveryStartUtc { get; set; }
    public DateTime? FreeDeliveryEndUtc   { get; set; }

    [MaxLength(200)]
    public string ContactEmail { get; set; } = string.Empty;

    [MaxLength(20)]
    public string ContactPhone { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Address { get; set; }

    /// <summary>Google Search Console's proof that the site is ours.</summary>
    [MaxLength(100)]
    public string? GoogleVerification { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// True right now if the admin has turned on the free-delivery promotional
    /// window and "now" (UTC) falls inside it. Works for every visitor, with no
    /// per-user or usage-count limit — it's purely time-boxed.
    /// </summary>
    [NotMapped]
    public bool IsFreeDeliveryActiveNow =>
        FreeDeliveryEnabled &&
        (!FreeDeliveryStartUtc.HasValue || DateTime.UtcNow >= FreeDeliveryStartUtc.Value) &&
        (!FreeDeliveryEndUtc.HasValue   || DateTime.UtcNow <= FreeDeliveryEndUtc.Value);
}
