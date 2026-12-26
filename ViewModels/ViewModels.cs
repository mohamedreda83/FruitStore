using System.ComponentModel.DataAnnotations;
using FruitStore.Models;
using Microsoft.AspNetCore.Http;

namespace FruitStore.ViewModels;

// ─── Auth ────────────────────────────────────────────

public class LoginViewModel
{
    [Required(ErrorMessage="البريد الإلكتروني أو اسم المستخدم مطلوب")]
    [Display(Name="البريد الإلكتروني أو اسم المستخدم")]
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
    [RegularExpression(@"^\+?[0-9\s\-]{8,19}$", ErrorMessage="رقم الهاتف غير صحيح")]
    [Display(Name="رقم الهاتف")]
    public string Phone { get; set; } = string.Empty;

    // Delivery type — validated server-side
    [Display(Name="طريقة الاستلام")]
    public DeliveryType DeliveryType { get; set; } = DeliveryType.Delivery;

    public PaymentMethod PaymentMethod { get; set; }

    /// <summary>Null when the shop does not take transfers right now.</summary>
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public FruitStore.Services.WalletInfo? Wallet { get; set; }

    // Address fields — NOT [Required] here; controller validates them conditionally
    [MaxLength(200)][Display(Name="العنوان التفصيلي")]    public string? Street  { get; set; }
    [MaxLength(100)][Display(Name="المدينة")]              public string? City    { get; set; }
    [MaxLength(100)][Display(Name="المحافظة / المنطقة")]  public string? State   { get; set; }
    [MaxLength(20)] [Display(Name="الرمز البريدي")]        public string? ZipCode { get; set; }
    [MaxLength(100)][Display(Name="الدولة")]               public string? Country { get; set; }

    // Optional precise map pin (set via "choose on map" or "use my location")
    public double? Latitude  { get; set; }
    public double? Longitude { get; set; }

    [MaxLength(50)] [Display(Name="كود الخصم")] public string? CouponCode { get; set; }
    [MaxLength(1000)][Display(Name="ملاحظات")]   public string? Notes      { get; set; }

    public int?          SelectedAddressId { get; set; }
    public List<Address> SavedAddresses    { get; set; } = new();
    public Cart?         Cart              { get; set; }
    public decimal       ShippingFee       { get; set; }
    public List<Coupon>  AvailableCoupons  { get; set; } = new();

    /// <summary>True when the admin's site-wide free-delivery promo window is
    /// currently active, so the checkout page can show delivery as free (with the
    /// original fee crossed out) before the person applies any coupon at all.</summary>
    public bool IsFreeDeliveryPromoActive { get; set; }
    /// <summary>A free delivery won in the game, used up by this order.</summary>
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever] public GameWinner? GamePrize { get; set; }

    /// <summary>First-order discount this customer will get (0 when it doesn't apply).</summary>
    public decimal WelcomeDiscount { get; set; }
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
    public string? Description { get; set; }

    [Required(ErrorMessage="السعر مطلوب")]
    [Range(0.01, 9999999, ErrorMessage="السعر يجب أن يكون أكبر من صفر")]
    [Display(Name="السعر (جنيه مصري)")]
    public decimal Price { get; set; }

    [Required(ErrorMessage="الكمية مطلوبة")]
    [Range(0, 9999999, ErrorMessage="الكمية يجب أن تكون صفراً أو أكثر")]
    [Display(Name="الكمية المتاحة")]
    public decimal StockQuantity { get; set; }

    [MaxLength(100)][Display(Name="وحدة القياس")]
    public string Unit { get; set; } = "كجم";

    [Required(ErrorMessage="التصنيف مطلوب"), MaxLength(100)][Display(Name="التصنيف")]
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

// ─── Admin: user management ─────────────────────────

public class UserEditViewModel
{
    public string Id { get; set; } = string.Empty;

    [Required(ErrorMessage="الاسم الأول مطلوب")]
    [Display(Name="الاسم الأول")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage="اسم العائلة مطلوب")]
    [Display(Name="اسم العائلة")]
    public string LastName { get; set; } = string.Empty;

    [Required(ErrorMessage="البريد الإلكتروني مطلوب")]
    [EmailAddress(ErrorMessage="صيغة البريد غير صحيحة")]
    [Display(Name="البريد الإلكتروني")]
    public string Email { get; set; } = string.Empty;

    [Display(Name="رقم الهاتف")]
    public string? PhoneNumber { get; set; }

    // Display-only — the actual change happens through the separate
    // ToggleUserRole action/button, not through saving this form.
    public bool IsAdmin { get; set; }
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
    public string? Description { get; set; }

    // Legacy — no longer collected from the admin form. Every coupon's only effect
    // is waiving the delivery fee, so there's nothing to configure here anymore.
    public decimal DiscountPercent { get; set; } = 0;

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
    /// <summary>False for an account that has only ever used Google sign-in.</summary>
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public bool HasPassword { get; set; } = true;

    [DataType(DataType.Password)]
    [Display(Name="كلمة المرور الحالية")]
    public string? CurrentPassword { get; set; }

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
    public string? ZipCode { get; set; }

    [Required(ErrorMessage="الدولة مطلوبة"), MaxLength(100)]
    [Display(Name="الدولة")]
    public string Country { get; set; } = string.Empty;

    // Optional precise map pin (set via "choose on map" or "use my location")
    public double? Latitude  { get; set; }
    public double? Longitude { get; set; }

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

    [MaxLength(500)][Display(Name="الشعار النصي")]
    public string? Slogan { get; set; }

    public IFormFile? LogoFile        { get; set; }
    public string?    CurrentLogoPath { get; set; }

    [Display(Name="ارجع للوجو الأساسي")]
    public bool RemoveLogo { get; set; }

    [Required][Range(0, 9999999)]
    [Display(Name="رسوم التوصيل (جنيه مصري)")]
    public decimal ShippingFee { get; set; }

    [Display(Name="تفعيل خصم الترحيب")]
    public bool WelcomeDiscountEnabled { get; set; }

    [Range(1, 100)][Display(Name="نسبة خصم الترحيب %")]
    public decimal WelcomeDiscountPercent { get; set; }

    [Display(Name="تفعيل التوصيل المجاني")]
    public bool FreeDeliveryEnabled { get; set; }

    [Display(Name="بداية فترة التوصيل المجاني")]
    public DateTime? FreeDeliveryStart { get; set; }

    [Display(Name="نهاية فترة التوصيل المجاني")]
    public DateTime? FreeDeliveryEnd { get; set; }

    [EmailAddress(ErrorMessage="بريد إلكتروني غير صحيح"), MaxLength(200)][Display(Name="البريد الإلكتروني للتواصل")]
    public string? ContactEmail { get; set; }

    [MaxLength(20)][Display(Name="رقم هاتف التواصل")]
    public string? ContactPhone { get; set; }

    [MaxLength(500)][Display(Name="عنوان المحل")]
    public string? Address { get; set; }

    [MaxLength(400)][Display(Name="كود التحقق من Google Search Console")]
    public string? GoogleVerification { get; set; }
}

public class UnlockSettingsViewModel
{
    public bool FirstTime { get; set; }
    public string? ReturnUrl { get; set; }

    [DataType(DataType.Password)]
    public string? Password { get; set; }

    /// <summary>First time only: the new settings password, typed twice.</summary>
    [DataType(DataType.Password)] public string? NewPassword { get; set; }
    [DataType(DataType.Password)] public string? ConfirmPassword { get; set; }
}

public class EmailSettingsViewModel
{
    [Display(Name="شغّل إرسال الإيميلات")]
    public bool Enabled { get; set; }

    [Required(ErrorMessage="اكتب سيرفر الإرسال"), MaxLength(200)]
    [RegularExpression(@"^[A-Za-z0-9.-]+$", ErrorMessage="عنوان السيرفر مش مكتوب صح")]
    [Display(Name="سيرفر الإرسال (SMTP)")]
    public string Host { get; set; } = "smtp.gmail.com";

    [AllowedValues(465, 587, 2525, ErrorMessage="المنفذ لازم يكون 587 أو 465 أو 2525")]
    [Display(Name="المنفذ")]
    public int Port { get; set; } = 587;

    [Required(ErrorMessage="اكتب الإيميل اللي هيبعت"), EmailAddress(ErrorMessage="الإيميل مش مكتوب صح"), MaxLength(200)]
    [Display(Name="الإيميل اللي هيبعت")]
    public string? User { get; set; }

    [MaxLength(200), DataType(DataType.Password)]
    [Display(Name="باسورد التطبيقات")]
    public string? Password { get; set; }

    [Required(ErrorMessage="اكتب الاسم اللي هيظهر للعميل"), MaxLength(100)]
    [Display(Name="الاسم اللي هيظهر للعميل")]
    public string? SenderName { get; set; }

    [EmailAddress(ErrorMessage="الإيميل مش مكتوب صح"), MaxLength(200)]
    [Display(Name="إيميل يوصله الطلبات والشكاوى")]
    public string? NotifyEmail { get; set; }

    public bool HasPassword { get; set; }
    public DateTime? LastSentAt { get; set; }
    public DateTime? LastErrorAt { get; set; }
    public string? LastError { get; set; }
}

public class WalletSettingsViewModel : IValidatableObject
{
    [Display(Name="شغّل الدفع بالتحويل")]
    public bool Enabled { get; set; }

    [RegularExpression(@"^01[0125][0-9]{8}$", ErrorMessage="رقم المحفظة 11 رقم ويبدأ بـ 010 أو 011 أو 012 أو 015")]
    [Display(Name="رقم المحفظة")]
    public string? Number { get; set; }

    [MaxLength(100)][Display(Name="الاسم المسجّل على المحفظة")]
    public string? Holder { get; set; }

    [MaxLength(100), RegularExpression(@"^[A-Za-z0-9._-]+@instapay$", ErrorMessage="عنوان إنستاباي بيكون زي name@instapay")]
    [Display(Name="عنوان إنستاباي (اختياري)")]
    public string? InstaPay { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Enabled && string.IsNullOrWhiteSpace(Number) && string.IsNullOrWhiteSpace(InstaPay))
            yield return new ValidationResult("اكتب رقم المحفظة أو عنوان إنستاباي قبل ما تشغّل الدفع بالتحويل.", [nameof(Number)]);
    }
}

public class AiSettingsViewModel
{
    [MaxLength(300), DataType(DataType.Password)]
    [Display(Name="مفتاح OpenRouter (API key)")]
    public string? ApiKey { get; set; }

    [Required(ErrorMessage="اكتب اسم الموديل"), MaxLength(100)]
    [RegularExpression(@"^[A-Za-z0-9._:/-]+$", ErrorMessage="اسم الموديل حروف إنجليزي وأرقام بس")]
    [Display(Name="الموديل")]
    public string ModelName { get; set; } = "";

    public bool HasKey { get; set; }
}

public class ChangeSettingsPasswordViewModel
{
    [Required(ErrorMessage="اكتب الباسورد الحالي"), DataType(DataType.Password)][Display(Name="باسورد الإعدادات الحالي")]
    public string Current { get; set; } = "";

    [Required(ErrorMessage="اكتب الباسورد الجديد"), StringLength(100, MinimumLength=8, ErrorMessage="الباسورد 8 حروف على الأقل"), DataType(DataType.Password)]
    [Display(Name="الباسورد الجديد")]
    public string New { get; set; } = "";

    [Compare(nameof(New), ErrorMessage="الباسوردين مش زي بعض"), DataType(DataType.Password)][Display(Name="اكتبه تاني")]
    public string Confirm { get; set; } = "";
}

public class SupportFormViewModel
{
    public SupportType Type { get; set; }

    [Required(ErrorMessage="اكتب اسمك"), MaxLength(100)][Display(Name="الاسم")]
    public string Name { get; set; } = "";

    [MaxLength(20), RegularExpression(@"^\+?[0-9\s-]{8,20}$", ErrorMessage="رقم التليفون مش مكتوب صح")][Display(Name="رقم التليفون")]
    public string? Phone { get; set; }

    [EmailAddress(ErrorMessage="الإيميل مش مكتوب صح"), MaxLength(200)][Display(Name="الإيميل")]
    public string? Email { get; set; }

    [Range(1, int.MaxValue, ErrorMessage="رقم الطلب مش صح")][Display(Name="رقم الطلب، لو الموضوع يخص طلب")]
    public int? OrderId { get; set; }

    [Required(ErrorMessage="اكتب رسالتك"), StringLength(2000, MinimumLength=5, ErrorMessage="اكتب تفاصيل أكتر شوية (لحد 2000 حرف)")][Display(Name="رسالتك")]
    public string Message { get; set; } = "";

    /// <summary>Hidden from people; only spam robots fill it in.</summary>
    public string? Website { get; set; }
}
