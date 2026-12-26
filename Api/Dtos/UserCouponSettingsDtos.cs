using System.ComponentModel.DataAnnotations;

namespace FruitStore.Api.Dtos;

// ─── Users ───────────────────────────────────────────
public record UserDto(
    string Id, string FirstName, string LastName, string FullName,
    string? Email, string? PhoneNumber, List<string> Roles, bool IsLocked, DateTime CreatedAt, string? UserName);

public class UserUpdateRequest
{
    [Required(ErrorMessage = "الاسم الأول مطلوب"), MaxLength(100)]
    public string FirstName { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? LastName { get; set; }

    [Required(ErrorMessage = "البريد الإلكتروني مطلوب"), EmailAddress(ErrorMessage = "صيغة البريد غير صحيحة"), MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    [MaxLength(30)]
    public string? PhoneNumber { get; set; }
}

// ─── Notifications ───────────────────────────────────
public record NotificationDto(int Id, string Type, string Title, string Message, int? OrderId, DateTime CreatedAt, bool IsRead, int? SupportId = null);
public record NotificationListDto(int UnreadCount, List<NotificationDto> Items);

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

    /// <summary>Not used: every coupon waives the delivery fee. Accepted so older app versions keep working.</summary>
    [Range(0, 100, ErrorMessage = "النسبة بين 0 و 100")]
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
    string ContactEmail, string ContactPhone, string? Address, DateTime UpdatedAt,
    bool FreeDeliveryEnabled, DateTime? FreeDeliveryStart, DateTime? FreeDeliveryEnd, bool FreeDeliveryActiveNow, string? GoogleVerification);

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

    [EmailAddress(ErrorMessage = "صيغة البريد غير صحيحة"), MaxLength(200)]
    public string? ContactEmail { get; set; }

    [MaxLength(20)]
    public string? ContactPhone { get; set; }

    [MaxLength(500)]
    public string? Address { get; set; }

    /// <summary>Leave out to keep the free-delivery period as it is (older app versions do not send it).</summary>
    public bool? FreeDeliveryEnabled { get; set; }
    public DateTime? FreeDeliveryStart { get; set; }
    public DateTime? FreeDeliveryEnd { get; set; }

    /// <summary>Google Search Console's code or whole meta tag. Leave out to keep it as it is; empty removes it.</summary>
    [MaxLength(400)]
    public string? GoogleVerification { get; set; }

    /// <summary>true = go back to the shop's built-in logo.</summary>
    public bool RemoveLogo { get; set; }

    /// <summary>Optional new logo (jpg / jpeg / png / webp, max 5 MB).</summary>
    public IFormFile? LogoFile { get; set; }
}

// ─── Dashboard ───────────────────────────────────────
public record DashboardDto(
    int TotalProducts, int ActiveProducts, int TotalOrders, int PendingOrders, int TotalUsers,
    decimal TotalRevenue, Dictionary<string, int> OrdersByStatus,
    List<OrderListItemDto> RecentOrders, List<ProductDto> LowStockProducts,
    int TodayOrders, decimal TodayRevenue, int UnreadNotifications, int NewSupportMessages);
