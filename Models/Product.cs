using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FruitStore.Models;

public class Product
{
    public int Id { get; set; }

    [Required, MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string Description { get; set; } = string.Empty;

    [Required, Column(TypeName = "decimal(18,2)")]
    public decimal Price { get; set; }

    [Required, Column(TypeName = "decimal(18,3)")]
    public decimal StockQuantity { get; set; }

    [MaxLength(100)]
    public string Unit { get; set; } = "kg"; // kg, piece, etc.

    [MaxLength(100)]
    public string Category { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    // Offer
    [Column(TypeName = "decimal(18,2)")]
    public decimal? OfferPrice { get; set; }
    public DateTime? OfferStartDate { get; set; }
    public DateTime? OfferEndDate { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    // Navigation
    public ICollection<ProductImage> Images { get; set; } = new List<ProductImage>();
    public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();

    // Computed
    [NotMapped]
    public bool HasActiveOffer =>
        OfferPrice.HasValue &&
        OfferStartDate.HasValue &&
        OfferEndDate.HasValue &&
        DateTime.UtcNow >= OfferStartDate.Value &&
        DateTime.UtcNow <= OfferEndDate.Value;

    [NotMapped]
    public decimal EffectivePrice => HasActiveOffer ? OfferPrice!.Value : Price;

    [NotMapped]
    public string? PrimaryImage => Images.FirstOrDefault(i => i.IsPrimary)?.ImagePath
                                   ?? Images.FirstOrDefault()?.ImagePath;
}
