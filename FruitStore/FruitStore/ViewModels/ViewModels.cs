using System.ComponentModel.DataAnnotations;
using FruitStore.Models;
using Microsoft.AspNetCore.Http;

namespace FruitStore.ViewModels;

// ─── Auth ────────────────────────────────────────────

public class LoginViewModel
{
    [Required(ErrorMessage="البريد الإلكتروني مطلوب")]
    [EmailAddress(ErrorMessage="صيغة البريد غير صحيحة")]
    [Display(Name="البريد الإلكتروني")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage="كلمة المرور مطلوبة")]
    [DataType(DataType.Password)]
    [Display(Name="كلمة المرور")]
    public string Password { get; set; } = string.Empty;

    [Display(Name="تذكّرني")]
    public bool RememberMe { get; set; }
    public string? ReturnUrl { get; set; }
}

public class RegisterViewModel
{
    [Required(ErrorMessage="الاسم الأول مطلوب"), MaxLength(100)]
    [Display(Name="الاسم الأول")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage="اسم العائلة مطلوب"), MaxLength(100)]
    [Display(Name="اسم العائلة")]
    public string LastName { get; set; } = string.Empty;

    [Required(ErrorMessage="البريد الإلكتروني مطلوب")]
    [EmailAddress(ErrorMessage="بريد إلكتروني غير صحيح")]
    [Display(Name="البريد الإلكتروني")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage="كلمة المرور مطلوبة"), MinLength(8, ErrorMessage="8 أحرف على الأقل")]
    [DataType(DataType.Password)]
    [Display(Name="كلمة المرور")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage="تأكيد كلمة المرور مطلوب")]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage="كلمتا المرور غير متطابقتين")]
    [Display(Name="تأكيد كلمة المرور")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

// ─── Checkout ────────────────────────────────────────

public class CheckoutViewModel
{
    [Required(ErrorMessage="الاسم الكامل مطلوب"), MaxLength(100)]
    [Display(Name="الاسم الكامل")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage="البريد الإلكتروني مطلوب")]
    [EmailAddress(ErrorMessage="بريد إلكتروني غير صحيح")]
    [Display(Name="البريد الإلكتروني")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage="رقم الهاتف مطلوب"), MaxLength(20)]
    [Display(Name="رقم الهاتف")]
    public string Phone { get; set; } = string.Empty;

    // Delivery type — validated server-side
    [Display(Name="طريقة الاستلام")]
    public DeliveryType DeliveryType { get; set; } = DeliveryType.Delivery;

    // Address fields — NOT [Required] here; controller validates them conditionally
    [MaxLength(200)][Display(Name="العنوان التفصيلي")]    public string? Street  { get; set; }
    [MaxLength(100)][Display(Name="المدينة")]              public string? City    { get; set; }
    [MaxLength(100)][Display(Name="المحافظة / المنطقة")]  public string? State   { get; set; }
    [MaxLength(20)] [Display(Name="الرمز البريدي")]        public string? ZipCode { get; set; }
    [MaxLength(100)][Display(Name="الدولة")]               public string? Country { get; set; }

    [MaxLength(50)] [Display(Name="كود الخصم")] public string? CouponCode { get; set; }
    [MaxLength(1000)][Display(Name="ملاحظات")]   public string? Notes      { get; set; }

    public int?          SelectedAddressId { get; set; }
    public List<Address> SavedAddresses    { get; set; } = new();
    public Cart?         Cart              { get; set; }
    public decimal       ShippingFee       { get; set; }
    public List<Coupon>  AvailableCoupons  { get; set; } = new();
}

// ─── Product ─────────────────────────────────────────

public class ProductListViewModel
{
    public IEnumerable<Product>  Products         { get; set; } = new List<Product>();
    public IEnumerable<string>   Categories       { get; set; } = new List<string>();
    public string?               SelectedCategory { get; set; }
    public string?               Search           { get; set; }
    public int CurrentPage { get; set; } = 1;
    public int TotalPages  { get; set; }
    public int TotalCount  { get; set; }
    public int PageSize    { get; set; } = 12;
}

public class ProductFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage="اسم المنتج مطلوب"), MaxLength(200)]
    [Display(Name="اسم المنتج")]
    public string Name { get; set; } = string.Empty;

    [MaxLength(2000)][Display(Name="الوصف")]
    public string Description { get; set; } = string.Empty;

    [Required(ErrorMessage="السعر مطلوب")]
    [Range(0.01, 9999999, ErrorMessage="السعر يجب أن يكون أكبر من صفر")]
    [Display(Name="السعر (جنيه مصري)")]
    public decimal Price { get; set; }

    [Required(ErrorMessage="الكمية مطلوبة")]
    [Range(0, int.MaxValue, ErrorMessage="الكمية يجب أن تكون صفراً أو أكثر")]
    [Display(Name="الكمية المتاحة")]
    public int StockQuantity { get; set; }

    [MaxLength(100)][Display(Name="وحدة القياس")]
    public string Unit { get; set; } = "كجم";

    [MaxLength(100)][Display(Name="التصنيف")]
    public string Category { get; set; } = string.Empty;

    [Display(Name="نشط")]
    public bool IsActive { get; set; } = true;

    [Range(0.01, 9999999)][Display(Name="سعر العرض (جنيه مصري)")]
    public decimal? OfferPrice { get; set; }

    [Display(Name="تاريخ بدء العرض")]   public DateTime? OfferStartDate { get; set; }
    [Display(Name="تاريخ انتهاء العرض")] public DateTime? OfferEndDate   { get; set; }

    public List<IFormFile>    NewImages      { get; set; } = new();
    public List<ProductImage> ExistingImages { get; set; } = new();
    public List<int>          ImagesToDelete { get; set; } = new();
    public int?               PrimaryImageId { get; set; }
}

// ─── Admin Dashboard ─────────────────────────────────

public class AdminDashboardViewModel
{
    public int     TotalProducts { get; set; }
    public int     TotalOrders   { get; set; }
    public int     PendingOrders { get; set; }
    public int     TotalUsers    { get; set; }
    public decimal TotalRevenue  { get; set; }
    public IEnumerable<Order>   RecentOrders     { get; set; } = new List<Order>();
    public IEnumerable<Product> LowStockProducts { get; set; } = new List<Product>();
}

public class OrderManagementViewModel
{
    public IEnumerable<Order> Orders       { get; set; } = new List<Order>();
    public string?            StatusFilter { get; set; }
    public int CurrentPage { get; set; }
    public int TotalPages  { get; set; }
}

// ─── Coupon ──────────────────────────────────────────

public class CouponFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage="كود الخصم مطلوب"), MaxLength(50)]
    [RegularExpression(@"^[A-Za-z0-9]+$", ErrorMessage="الكود يحتوي على أحرف وأرقام فقط")]
    [Display(Name="كود الخصم")]
    public string Code { get; set; } = string.Empty;

    [MaxLength(200)][Display(Name="الوصف")]
    public string Description { get; set; } = string.Empty;

    [Required(ErrorMessage="نسبة الخصم مطلوبة")]
    [Range(1, 100, ErrorMessage="النسبة بين 1 و 100")]
    [Display(Name="نسبة الخصم %")]
    public decimal DiscountPercent { get; set; }

    [Required][Range(1, int.MaxValue)]
    [Display(Name="الحد الأقصى للاستخدام")]
    public int MaxUsageCount { get; set; } = 100;

    [Display(Name="تاريخ الانتهاء")]
    public DateTime? ExpirationDate { get; set; }

    [Display(Name="مفعّل")]
    public bool IsActive { get; set; } = true;
}

// ─── Profile ─────────────────────────────────────────

public class ProfileViewModel
{
    [Required(ErrorMessage="الاسم الأول مطلوب"), MaxLength(100)]
    [Display(Name="الاسم الأول")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage="اسم العائلة مطلوب"), MaxLength(100)]
    [Display(Name="اسم العائلة")]
    public string LastName { get; set; } = string.Empty;

    [EmailAddress][Display(Name="البريد الإلكتروني")]
    public string Email { get; set; } = string.Empty;

    [MaxLength(20)][Display(Name="رقم الهاتف")]
    public string? PhoneNumber { get; set; }
}

public class ChangePasswordViewModel
{
    [Required(ErrorMessage="كلمة المرور الحالية مطلوبة")]
    [DataType(DataType.Password)]
    [Display(Name="كلمة المرور الحالية")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage="كلمة المرور الجديدة مطلوبة"), MinLength(8)]
    [DataType(DataType.Password)]
    [Display(Name="كلمة المرور الجديدة")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage="تأكيد كلمة المرور مطلوب")]
    [DataType(DataType.Password)]
    [Compare(nameof(NewPassword), ErrorMessage="كلمتا المرور غير متطابقتين")]
    [Display(Name="تأكيد كلمة المرور الجديدة")]
    public string ConfirmNewPassword { get; set; } = string.Empty;
}

// ─── Address ─────────────────────────────────────────

public class AddressFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage="الاسم الكامل مطلوب"), MaxLength(100)]
    [Display(Name="الاسم الكامل")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage="رقم الهاتف مطلوب"), MaxLength(20)]
    [Display(Name="رقم الهاتف")]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage="العنوان مطلوب"), MaxLength(200)]
    [Display(Name="العنوان التفصيلي")]
    public string Street { get; set; } = string.Empty;

    [Required(ErrorMessage="المدينة مطلوبة"), MaxLength(100)]
    [Display(Name="المدينة")]
    public string City { get; set; } = string.Empty;

    [Required(ErrorMessage="المحافظة مطلوبة"), MaxLength(100)]
    [Display(Name="المحافظة / المنطقة")]
    public string State { get; set; } = string.Empty;

    [MaxLength(20)][Display(Name="الرمز البريدي")]
    public string ZipCode { get; set; } = string.Empty;

    [Required(ErrorMessage="الدولة مطلوبة"), MaxLength(100)]
    [Display(Name="الدولة")]
    public string Country { get; set; } = string.Empty;

    [Display(Name="تعيين كعنوان افتراضي")]
    public bool IsDefault { get; set; }
}

// ─── Site Settings ───────────────────────────────────

public class SiteSettingsViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage="اسم الموقع مطلوب"), MaxLength(200)]
    [Display(Name="اسم الموقع")]
    public string SiteName { get; set; } = string.Empty;

    [MaxLength(500)][Display(Name="الشعار / الوصف")]
    public string Slogan { get; set; } = string.Empty;

    public IFormFile? LogoFile        { get; set; }
    public string?    CurrentLogoPath { get; set; }

    [Required][Range(0, 9999999)]
    [Display(Name="رسوم التوصيل (جنيه مصري)")]
    public decimal ShippingFee { get; set; }

    [Display(Name="تفعيل خصم الترحيب")]
    public bool WelcomeDiscountEnabled { get; set; }

    [Range(1, 100)][Display(Name="نسبة خصم الترحيب %")]
    public decimal WelcomeDiscountPercent { get; set; }

    [EmailAddress, MaxLength(200)][Display(Name="البريد الإلكتروني للتواصل")]
    public string ContactEmail { get; set; } = string.Empty;

    [MaxLength(20)][Display(Name="رقم هاتف التواصل")]
    public string ContactPhone { get; set; } = string.Empty;

    [MaxLength(500)][Display(Name="عنوان المحل")]
    public string? Address { get; set; }
}
