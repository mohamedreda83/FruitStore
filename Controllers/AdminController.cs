using System.Security.Claims;
using FruitStore.Data;
using FruitStore.Infrastructure;
using FruitStore.Interfaces;
using FruitStore.Models;
using FruitStore.Services;
using FruitStore.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Controllers;

[Authorize(Roles = "Admin")]
public class AdminController : Controller
{
    private readonly AppDbContext _context;
    private readonly IProductRepository _productRepo;
    private readonly IOrderRepository _orderRepo;
    private readonly ICouponRepository _couponRepo;
    private readonly ISiteSettingsRepository _settingsRepo;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ImageService _imageService;
    private readonly IWhatsAppMessageService _whatsApp;
    private readonly IAdminNotificationService _notifier;

    public AdminController(
        AppDbContext context,
        IProductRepository productRepo,
        IOrderRepository orderRepo,
        ICouponRepository couponRepo,
        ISiteSettingsRepository settingsRepo,
        UserManager<ApplicationUser> userManager,
        ImageService imageService,
        IWhatsAppMessageService whatsApp,
        IAdminNotificationService notifier)
    {
        _context = context;
        _productRepo = productRepo;
        _orderRepo = orderRepo;
        _couponRepo = couponRepo;
        _settingsRepo = settingsRepo;
        _userManager = userManager;
        _imageService = imageService;
        _whatsApp = whatsApp;
        _notifier = notifier;
    }

    // ===== DASHBOARD =====

    public async Task<IActionResult> Index()
    {
        var vm = new AdminDashboardViewModel
        {
            TotalProducts = await _productRepo.GetTotalCountAsync(true),
            TotalOrders = await _orderRepo.GetTotalCountAsync(),
            PendingOrders = await _orderRepo.GetTotalCountAsync(OrderStatus.Pending),
            TotalUsers = await _userManager.Users.CountAsync(),
            TotalRevenue = await _orderRepo.GetRevenueAsync(),
            RecentOrders = await _orderRepo.GetAllAsync(1, 5),
            LowStockProducts = await _context.Products
                .Where(p => p.IsActive && p.StockQuantity <= 10)
                .OrderBy(p => p.StockQuantity).Take(5).ToListAsync()
        };
        return View(vm);
    }

    // ===== PRODUCTS =====

    public async Task<IActionResult> Products(string? search, int page = 1)
    {
        const int pageSize = 15;
        page = Math.Max(page, 1);
        var products = await _productRepo.GetPagedAsync(page, pageSize, null, search, includeInactive: true);
        var total = await _productRepo.GetFilteredCountAsync(null, search, includeInactive: true);

        ViewBag.Search = search;
        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = (int)Math.Ceiling(total / (double)pageSize);
        return View(products);
    }

    public IActionResult CreateProduct() => View(new ProductFormViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateProduct(ProductFormViewModel model)
    {
        ValidateProductForm(model);
        if (!ModelState.IsValid) return View(model);

        var product = new Product
        {
            Name = model.Name,
            Description = model.Description ?? "",
            Price = model.Price,
            StockQuantity = model.StockQuantity,
            Unit = model.Unit,
            Category = model.Category,
            IsActive = model.IsActive,
            OfferPrice = model.OfferPrice,
            OfferStartDate = model.OfferStartDate?.FromCairo(),
            OfferEndDate = model.OfferEndDate?.FromCairo()
        };

        await _productRepo.CreateAsync(product);

        if (model.NewImages.Any())
        {
            bool first = true;
            int saved = 0;
            foreach (var file in model.NewImages)
            {
                var path = await _imageService.SaveImageAsync(file);
                if (path != null)
                {
                    _context.ProductImages.Add(new ProductImage
                    {
                        ProductId = product.Id,
                        ImagePath = path,
                        IsPrimary = first,
                        SortOrder = saved++
                    });
                    first = false;
                }
            }
            await _context.SaveChangesAsync();
            WarnAboutSkippedImages(model.NewImages.Count - saved);
        }

        TempData["Success"] = "تم إنشاء المنتج بنجاح.";
        return RedirectToAction("Products");
    }

    public async Task<IActionResult> EditProduct(int id)
    {
        var product = await _productRepo.GetByIdAsync(id);
        if (product == null) return NotFound();

        return View(new ProductFormViewModel
        {
            Id = product.Id,
            Name = product.Name,
            Description = product.Description,
            Price = product.Price,
            StockQuantity = product.StockQuantity,
            Unit = product.Unit,
            Category = product.Category,
            IsActive = product.IsActive,
            OfferPrice = product.OfferPrice,
            OfferStartDate = product.OfferStartDate?.ToCairo(),
            OfferEndDate = product.OfferEndDate?.ToCairo(),
            ExistingImages = product.Images.ToList()
        });
    }

    private void ValidateProductForm(ProductFormViewModel model)
    {
        if (model.OfferPrice.HasValue)
        {
            if (model.OfferPrice >= model.Price)
                ModelState.AddModelError(nameof(model.OfferPrice), "سعر العرض يجب أن يكون أقل من السعر الأصلي.");
            if (!model.OfferStartDate.HasValue || !model.OfferEndDate.HasValue)
                ModelState.AddModelError(nameof(model.OfferStartDate), "حدّد بداية ونهاية العرض.");
            else if (model.OfferEndDate <= model.OfferStartDate)
                ModelState.AddModelError(nameof(model.OfferEndDate), "نهاية العرض يجب أن تكون بعد بدايته.");
        }
    }

    private void WarnAboutSkippedImages(int skipped)
    {
        if (skipped > 0)
            TempData["Error"] = $"لم يتم رفع {skipped} ملف: المسموح صور JPG أو PNG أو WebP بحد أقصى 5 ميجابايت.";
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditProduct(ProductFormViewModel model)
    {
        ValidateProductForm(model);
        if (!ModelState.IsValid)
        {
            model.ExistingImages = (await _productRepo.GetByIdAsync(model.Id))?.Images.ToList() ?? new();
            return View(model);
        }

        var product = await _productRepo.GetByIdAsync(model.Id);
        if (product == null) return NotFound();

        product.Name = model.Name;
        product.Description = model.Description ?? "";
        product.Price = model.Price;
        product.StockQuantity = model.StockQuantity;
        product.Unit = model.Unit;
        product.Category = model.Category;
        product.IsActive = model.IsActive;
        product.OfferPrice = model.OfferPrice;
        product.OfferStartDate = model.OfferStartDate?.FromCairo();
        product.OfferEndDate = model.OfferEndDate?.FromCairo();

        await _productRepo.UpdateAsync(product);

        // Delete requested images
        if (model.ImagesToDelete.Any())
        {
            var toDelete = await _context.ProductImages
                .Where(i => model.ImagesToDelete.Contains(i.Id) && i.ProductId == model.Id)
                .ToListAsync();
            foreach (var img in toDelete)
            {
                _imageService.DeleteImage(img.ImagePath);
                _context.ProductImages.Remove(img);
            }
            await _context.SaveChangesAsync();
        }

        // Set primary image
        if (model.PrimaryImageId.HasValue)
        {
            var allImages = await _context.ProductImages.Where(i => i.ProductId == model.Id).ToListAsync();
            allImages.ForEach(i => i.IsPrimary = i.Id == model.PrimaryImageId.Value);
            await _context.SaveChangesAsync();
        }

        // Add new images
        var images = await _context.ProductImages.Where(i => i.ProductId == product.Id).ToListAsync();
        var hasPrimary = images.Any(i => i.IsPrimary);
        var nextOrder = images.Count == 0 ? 0 : images.Max(i => i.SortOrder) + 1;
        var added = 0;
        foreach (var file in model.NewImages)
        {
            var path = await _imageService.SaveImageAsync(file);
            if (path != null)
            {
                _context.ProductImages.Add(new ProductImage
                {
                    ProductId = product.Id,
                    ImagePath = path,
                    IsPrimary = !hasPrimary,
                    SortOrder = nextOrder++
                });
                hasPrimary = true;
                added++;
            }
        }
        if (!hasPrimary && images.Count > 0) images.OrderBy(i => i.SortOrder).First().IsPrimary = true;
        WarnAboutSkippedImages(model.NewImages.Count - added);
        await _context.SaveChangesAsync();

        TempData["Success"] = "تم تحديث المنتج بنجاح.";
        return RedirectToAction("Products");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteProduct(int id)
    {
        await _productRepo.DeleteAsync(id);
        TempData["Success"] = "تم حذف المنتج.";
        return RedirectToAction("Products");
    }

    // ===== ORDERS =====

    public async Task<IActionResult> Orders(string? status, int page = 1)
    {
        const int pageSize = 20;
        page = Math.Max(page, 1);
        OrderStatus? filter = Enum.TryParse<OrderStatus>(status, out var parsed) && Enum.IsDefined(parsed) ? parsed : null;
        var orders = await _orderRepo.GetAllAsync(page, pageSize, filter);
        var total = await _orderRepo.GetTotalCountAsync(filter);

        ViewBag.StatusFilter = status;
        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = (int)Math.Ceiling(total / (double)pageSize);
        return View(orders);
    }

    public async Task<IActionResult> OrderDetails(int id)
    {
        var order = await _orderRepo.GetByIdAsync(id);
        if (order == null) return NotFound();
        return View(order);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateOrderStatus(int orderId, OrderStatus status)
    {
        if (!Enum.IsDefined(status) || !await _orderRepo.TryUpdateStatusAsync(orderId, status))
        {
            TempData["Error"] = "تعذّر تحديث حالة الطلب.";
            return RedirectToAction("OrderDetails", new { id = orderId });
        }

        // "Ready for Pickup" additionally prepares (never sends) a WhatsApp message
        // for the customer via the free wa.me deep-link — see IWhatsAppMessageService.
        // Every other status keeps the plain redirect it already had; nothing about
        // the existing workflow changes for them.
        if (status == OrderStatus.ReadyForPickup)
        {
            var order = await _orderRepo.GetByIdAsync(orderId, includeItems: true);
            if (order != null)
            {
                var (url, failReason) = _whatsApp.BuildReadyForPickupWhatsAppUrl(order);

                bool isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";
                if (isAjax)
                {
                    return Json(new
                    {
                        success = true,
                        status = status.ToString(),
                        whatsAppUrl = url,
                        whatsAppError = failReason
                    });
                }

                // Non-JS fallback: status is still updated either way — only the
                // WhatsApp step depends on having a valid phone number.
                TempData["Success"] = failReason == null
                    ? $"تم تحديث حالة الطلب #{orderId} إلى جاهز للاستلام."
                    : $"تم تحديث حالة الطلب #{orderId} إلى جاهز للاستلام. تنبيه: {failReason}";
                return RedirectToAction("OrderDetails", new { id = orderId });
            }
        }

        TempData["Success"] = $"تم تحديث حالة الطلب #{orderId}.";
        return RedirectToAction("OrderDetails", new { id = orderId });
    }

    // ===== USERS =====

    public async Task<IActionResult> Users()
    {
        var users = await _userManager.Users.OrderByDescending(u => u.CreatedAt).ToListAsync();
        var userRoles = new Dictionary<string, IList<string>>();
        foreach (var user in users)
            userRoles[user.Id] = await _userManager.GetRolesAsync(user);

        ViewBag.UserRoles = userRoles;
        return View(users);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleUserLock(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound();
        if (user.Id == _userManager.GetUserId(User))
        {
            TempData["Error"] = "لا يمكنك حظر حسابك الحالي.";
            return RedirectToAction("Users");
        }

        if (await _userManager.IsLockedOutAsync(user))
            await _userManager.SetLockoutEndDateAsync(user, null);
        else
        {
            await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
            await _userManager.UpdateSecurityStampAsync(user); // ends open sessions
        }

        TempData["Success"] = "تم تحديث حالة المستخدم.";
        return RedirectToAction("Users");
    }

    public async Task<IActionResult> EditUser(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user == null) return NotFound();

        var roles = await _userManager.GetRolesAsync(user);
        return View(new UserEditViewModel
        {
            Id = user.Id,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = user.Email ?? "",
            PhoneNumber = user.PhoneNumber,
            IsAdmin = roles.Contains("Admin")
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditUser(UserEditViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await _userManager.FindByIdAsync(model.Id);
        if (user == null) return NotFound();

        // Email/username must stay unique — let Identity validate that properly
        // instead of just overwriting and hoping for the best.
        if (!string.Equals(user.Email, model.Email, StringComparison.OrdinalIgnoreCase))
        {
            var setEmailResult = await _userManager.SetEmailAsync(user, model.Email);
            if (!setEmailResult.Succeeded)
            {
                foreach (var e in setEmailResult.Errors) ModelState.AddModelError("", e.Description);
                return View(model);
            }
            // Staff may sign in with a user name; customers' user name follows their email.
            if (user.UserName?.Contains('@') == true)
                await _userManager.SetUserNameAsync(user, model.Email);
        }

        user.FirstName = model.FirstName;
        user.LastName = model.LastName;
        user.PhoneNumber = model.PhoneNumber;
        user.UpdatedAt = DateTime.UtcNow;

        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            foreach (var e in updateResult.Errors) ModelState.AddModelError("", e.Description);
            return View(model);
        }

        TempData["Success"] = "تم تحديث بيانات المستخدم بنجاح.";
        return RedirectToAction("Users");
    }

    // Switches a user between "Admin" and "Customer". Refuses to demote the
    // last remaining admin, and refuses to let an admin demote themselves —
    // both would otherwise lock every admin out of the dashboard.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleUserRole(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound();

        var currentUserId = _userManager.GetUserId(User);
        var isCurrentlyAdmin = await _userManager.IsInRoleAsync(user, "Admin");

        if (isCurrentlyAdmin)
        {
            if (user.Id == currentUserId)
            {
                TempData["Error"] = "لا يمكنك إزالة صلاحية المدير عن حسابك الحالي.";
                return RedirectToAction("Users");
            }

            var adminsInRole = await _userManager.GetUsersInRoleAsync("Admin");
            if (adminsInRole.Count <= 1)
            {
                TempData["Error"] = "لا يمكن إزالة آخر مدير في الموقع.";
                return RedirectToAction("Users");
            }

            await _userManager.RemoveFromRoleAsync(user, "Admin");
            await _userManager.AddToRoleAsync(user, "Customer");
            TempData["Success"] = $"تم تحويل {user.FirstName} {user.LastName} إلى مستخدم عادي.";
        }
        else
        {
            if (await _userManager.IsInRoleAsync(user, "Customer"))
                await _userManager.RemoveFromRoleAsync(user, "Customer");
            await _userManager.AddToRoleAsync(user, "Admin");
            TempData["Success"] = $"تم ترقية {user.FirstName} {user.LastName} إلى مدير.";
        }

        await _userManager.UpdateSecurityStampAsync(user); // old role stops applying
        return RedirectToAction("Users");
    }

    // ===== NOTIFICATIONS =====

    [HttpGet]
    public async Task<IActionResult> RecentNotifications()
    {
        var notifications = await _notifier.GetRecentAsync();
        var unreadCount = await _notifier.GetUnreadCountAsync();
        return Json(new
        {
            unreadCount,
            notifications = notifications.Select(n => new
            {
                id = n.Id,
                type = n.Type.ToString(),
                title = n.Title,
                message = n.Message,
                url = n.Url,
                createdAt = n.CreatedAt,
                isRead = n.IsRead
            })
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkNotificationRead(int id)
    {
        await _notifier.MarkAsReadAsync(id);
        return Ok();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllNotificationsRead()
    {
        await _notifier.MarkAllAsReadAsync();
        return Ok();
    }

    // ===== COUPONS =====

    public async Task<IActionResult> Coupons()
    {
        var coupons = await _couponRepo.GetAllAsync();
        return View(coupons);
    }

    public IActionResult CreateCoupon() => View(new CouponFormViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCoupon(CouponFormViewModel model)
    {
        if (ModelState.IsValid && await _couponRepo.GetByCodeAsync(model.Code) != null)
            ModelState.AddModelError(nameof(model.Code), "كود الخصم موجود بالفعل.");
        if (!ModelState.IsValid) return View(model);

        await _couponRepo.CreateAsync(new Coupon
        {
            Code = model.Code.ToUpper(),
            Description = model.Description ?? "",
            DiscountPercent = model.DiscountPercent,
            MaxUsageCount = model.MaxUsageCount,
            ExpirationDate = model.ExpirationDate?.FromCairo(),
            IsActive = model.IsActive
        });

        TempData["Success"] = "تم إنشاء كود الخصم.";
        return RedirectToAction("Coupons");
    }

    public async Task<IActionResult> EditCoupon(int id)
    {
        var coupon = await _couponRepo.GetByIdAsync(id);
        if (coupon == null) return NotFound();

        return View(new CouponFormViewModel
        {
            Id = coupon.Id,
            Code = coupon.Code,
            Description = coupon.Description,
            DiscountPercent = coupon.DiscountPercent,
            MaxUsageCount = coupon.MaxUsageCount,
            ExpirationDate = coupon.ExpirationDate?.ToCairo(),
            IsActive = coupon.IsActive
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditCoupon(CouponFormViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var coupon = await _couponRepo.GetByIdAsync(model.Id);
        if (coupon == null) return NotFound();
        var sameCode = await _couponRepo.GetByCodeAsync(model.Code);
        if (sameCode != null && sameCode.Id != coupon.Id)
        {
            ModelState.AddModelError(nameof(model.Code), "كود الخصم موجود بالفعل.");
            return View(model);
        }

        coupon.Code = model.Code.ToUpper();
        coupon.Description = model.Description ?? "";
        coupon.DiscountPercent = model.DiscountPercent;
        coupon.MaxUsageCount = model.MaxUsageCount;
        coupon.ExpirationDate = model.ExpirationDate?.FromCairo();
        coupon.IsActive = model.IsActive;

        await _couponRepo.UpdateAsync(coupon);
        TempData["Success"] = "تم تحديث كود الخصم.";
        return RedirectToAction("Coupons");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCoupon(int id)
    {
        await _couponRepo.DeleteAsync(id);
        TempData["Success"] = "تم حذف كود الخصم.";
        return RedirectToAction("Coupons");
    }

    // ===== SITE SETTINGS =====

    public async Task<IActionResult> Settings()
    {
        var settings = await _settingsRepo.GetAsync();
        return View(new SiteSettingsViewModel
        {
            Id = settings.Id,
            SiteName = settings.SiteName,
            Slogan = settings.Slogan,
            CurrentLogoPath = settings.LogoPath,
            ShippingFee = settings.ShippingFee,
            WelcomeDiscountEnabled = settings.WelcomeDiscountEnabled,
            WelcomeDiscountPercent = settings.WelcomeDiscountPercent,
            FreeDeliveryEnabled = settings.FreeDeliveryEnabled,
            FreeDeliveryStart = settings.FreeDeliveryStartUtc?.ToCairo(),
            FreeDeliveryEnd = settings.FreeDeliveryEndUtc?.ToCairo(),
            ContactEmail = settings.ContactEmail,
            ContactPhone = settings.ContactPhone,
            Address = settings.Address
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Settings(SiteSettingsViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var settings = await _settingsRepo.GetAsync();
        settings.SiteName = model.SiteName;
        settings.Slogan = model.Slogan ?? "";
        settings.ShippingFee = model.ShippingFee;
        settings.WelcomeDiscountEnabled = model.WelcomeDiscountEnabled;
        settings.WelcomeDiscountPercent = model.WelcomeDiscountPercent;
        settings.FreeDeliveryEnabled = model.FreeDeliveryEnabled;
        settings.FreeDeliveryStartUtc = model.FreeDeliveryStart?.FromCairo();
        settings.FreeDeliveryEndUtc = model.FreeDeliveryEnd?.FromCairo();
        settings.ContactEmail = model.ContactEmail ?? "";
        settings.ContactPhone = model.ContactPhone ?? "";
        settings.Address = model.Address;

        if (model.LogoFile != null)
        {
            var newLogo = await _imageService.SaveImageAsync(model.LogoFile, "logos");
            if (newLogo == null)
            {
                ModelState.AddModelError(nameof(model.LogoFile), "اللوجو يجب أن يكون صورة JPG أو PNG أو WebP بحد أقصى 5 ميجابايت.");
                model.CurrentLogoPath = settings.LogoPath;
                return View(model);
            }
            _imageService.DeleteImage(settings.LogoPath);
            settings.LogoPath = newLogo;
        }
        else if (model.RemoveLogo)
        {
            _imageService.DeleteImage(settings.LogoPath);
            settings.LogoPath = null;
        }

        await _settingsRepo.UpdateAsync(settings);
        TempData["Success"] = "تم حفظ إعدادات الموقع.";
        return RedirectToAction("Settings");
    }
}
