using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FruitStore.Models;

public class SiteSettings
{
    public int Id { get; set; }

    [Required, MaxLength(200)]
    public string SiteName { get; set; } = "FruitStore";

    [MaxLength(500)]
    public string Slogan { get; set; } = "Fresh from the farm to your door";

    [MaxLength(500)]
    public string? LogoPath { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal ShippingFee { get; set; } = 5.00m;

    public bool WelcomeDiscountEnabled { get; set; } = true;

    [Column(TypeName = "decimal(5,2)")]
    public decimal WelcomeDiscountPercent { get; set; } = 10m;

    [MaxLength(200)]
    public string ContactEmail { get; set; } = "contact@fruitstore.com";

    [MaxLength(20)]
    public string ContactPhone { get; set; } = "+1 555-000-0000";

    [MaxLength(500)]
    public string? Address { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
