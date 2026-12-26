using System.ComponentModel.DataAnnotations;

namespace FruitStore.Api.Dtos;

// ─── Users ───────────────────────────────────────────
public record UserDto(
    string Id, string FirstName, string LastName, string FullName,
    string? Email, string? PhoneNumber, List<string> Roles, bool IsLocked, DateTime CreatedAt);

// ─── Coupons ─────────────────────────────────────────
public record CouponDto(
    int Id, string Code, string Description, decimal DiscountPercent, int MaxUsageCount, int UsedCount,
    DateTime? ExpirationDate, bool IsActive, bool IsValid, DateTime CreatedAt);

public class CouponRequest
{
    [Required(ErrorMessage = "كود الخصم مطلوب"), MaxLength(50)]
    [RegularExpression(@"^[A-Za-z0-9]+$", ErrorMessage = "الكود يحتوي على أحرف وأرقام فقط")]
    public string Code { get; set; } = string.Empty;

    [MaxLength(200)]
    public string? Description { get; set; }

    [Range(1, 100, ErrorMessage = "النسبة بين 1 و 100")]
    public decimal DiscountPercent { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "الحد الأقصى للاستخدام يجب أن يكون 1 على الأقل")]
    public int MaxUsageCount { get; set; } = 100;

    public DateTime? ExpirationDate { get; set; }

    public bool IsActive { get; set; } = true;
}

// ─── Site settings ───────────────────────────────────
public record SiteSettingsDto(
    int Id, string SiteName, string Slogan, string? LogoUrl, decimal ShippingFee,
    bool WelcomeDiscountEnabled, decimal WelcomeDiscountPercent,
    string ContactEmail, string ContactPhone, string? Address, DateTime UpdatedAt);

/// <summary>multipart/form-data (because of the optional logo file).</summary>
public class SiteSettingsRequest
{
    [Required(ErrorMessage = "اسم الموقع مطلوب"), MaxLength(200)]
    public string SiteName { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Slogan { get; set; }

    [Range(0, 9999999, ErrorMessage = "رسوم التوصيل غير صحيحة")]
    public decimal ShippingFee { get; set; }

    public bool WelcomeDiscountEnabled { get; set; }

    [Range(1, 100, ErrorMessage = "النسبة بين 1 و 100")]
    public decimal WelcomeDiscountPercent { get; set; }

    [Required(ErrorMessage = "البريد الإلكتروني للتواصل مطلوب"), EmailAddress, MaxLength(200)]
    public string ContactEmail { get; set; } = string.Empty;

    [MaxLength(20)]
    public string? ContactPhone { get; set; }

    [MaxLength(500)]
    public string? Address { get; set; }

    /// <summary>Optional new logo (jpg / jpeg / png / webp, max 5 MB).</summary>
    public IFormFile? LogoFile { get; set; }
}

// ─── Dashboard ───────────────────────────────────────
public record DashboardDto(
    int TotalProducts, int ActiveProducts, int TotalOrders, int PendingOrders, int TotalUsers,
    decimal TotalRevenue, Dictionary<string, int> OrdersByStatus,
    List<OrderListItemDto> RecentOrders, List<ProductDto> LowStockProducts);
