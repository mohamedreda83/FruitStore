using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FruitStore.Models;

public class Coupon
{
    public int Id { get; set; }

    [Required, MaxLength(50)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Legacy column, no longer used to compute a discount. Every coupon's only effect
    /// is now to waive the delivery fee entirely — kept here (unused) so existing rows/
    /// migrations don't need a destructive column drop.
    /// </summary>
    [Column(TypeName = "decimal(5,2)")]
    public decimal DiscountPercent { get; set; }

    public int MaxUsageCount { get; set; } = 100;
    public int UsedCount { get; set; } = 0;

    public DateTime? ExpirationDate { get; set; }
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    // Navigation
    public ICollection<CouponUsage> Usages { get; set; } = new List<CouponUsage>();

    // Computed
    [NotMapped]
    public bool IsValid =>
        IsActive &&
        UsedCount < MaxUsageCount &&
        (!ExpirationDate.HasValue || ExpirationDate.Value > DateTime.UtcNow);
}

public class CouponUsage
{
    public int Id { get; set; }
    public int CouponId { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;

    public int OrderId { get; set; }
    public DateTime UsedAt { get; set; } = DateTime.UtcNow;

    [ForeignKey(nameof(CouponId))]
    public Coupon Coupon { get; set; } = null!;

    [ForeignKey(nameof(UserId))]
    public ApplicationUser User { get; set; } = null!;
}
