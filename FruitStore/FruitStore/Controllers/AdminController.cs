using System.Security.Claims;
using FruitStore.Data;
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

    public AdminController(
        AppDbContext context,
        IProductRepository productRepo,
        IOrderRepository orderRepo,
        ICouponRepository couponRepo,
        ISiteSettingsRepository settingsRepo,
        UserManager<ApplicationUser> userManager,
        ImageService imageService)
    {
        _context = context;
        _productRepo = productRepo;
        _orderRepo = orderRepo;
        _couponRepo = couponRepo;
        _settingsRepo = settingsRepo;
        _userManager = userManager;
        _imageService = imageService;
    }

    // ===== DASHBOARD =====

    public async Task<IActionResult> Index()
    {
        var recentOrders = await _orderRepo.GetAllAsync(1, 5);
        var allOrders = await _orderRepo.GetAllAsync(1, int.MaxValue);
        var users = await _userManager.Users.ToListAsync();
        var lowStock = await _context.Products.Where(p => p.IsActive && p.StockQuantity <= 10).Take(5).ToListAsync();

        var vm = new AdminDashboardViewModel
        {
            TotalProducts = await _productRepo.GetTotalCountAsync(true),
            TotalOrders = await _orderRepo.GetTotalCountAsync(),
            PendingOrders = allOrders.Count(o => o.Status == OrderStatus.Pending),
            TotalUsers = users.Count,
            TotalRevenue = allOrders.Where(o => o.Status != OrderStatus.Cancelled).Sum(o => o.Total),
            RecentOrders = recentOrders,
            LowStockProducts = lowStock
        };
        return View(vm);
    }

    // ===== PRODUCTS =====

    public async Task<IActionResult> Products(string? search, int page = 1)
    {
        const int pageSize = 15;
        var products = await _productRepo.GetPagedAsync(page, pageSize, null, search, includeInactive: true);
        var total = await _productRepo.GetTotalCountAsync(true);

        ViewBag.Search = search;
        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = (int)Math.Ceiling(total / (double)pageSize);
        return View(products);
    }

    public IActionResult CreateProduct() => View(new ProductFormViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateProduct(ProductFormViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var product = new Product
        {
            Name = model.Name,
            Description = model.Description,
            Price = model.Price,
            StockQuantity = model.StockQuantity,
            Unit = model.Unit,
            Category = model.Category,
            IsActive = model.IsActive,
            OfferPrice = model.OfferPrice,
            OfferStartDate = model.OfferStartDate?.ToUniversalTime(),
            OfferEndDate = model.OfferEndDate?.ToUniversalTime()
        };

        await _productRepo.CreateAsync(product);

        if (model.NewImages.Any())
        {
            bool first = true;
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
                        SortOrder = first ? 0 : 1
                    });
                    first = false;
                }
            }
            await _context.SaveChangesAsync();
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
            OfferStartDate = product.OfferStartDate?.ToLocalTime(),
            OfferEndDate = product.OfferEndDate?.ToLocalTime(),
            ExistingImages = product.Images.ToList()
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditProduct(ProductFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.ExistingImages = (await _productRepo.GetByIdAsync(model.Id))?.Images.ToList() ?? new();
            return View(model);
        }

        var product = await _productRepo.GetByIdAsync(model.Id);
        if (product == null) return NotFound();

        product.Name = model.Name;
        product.Description = model.Description;
        product.Price = model.Price;
        product.StockQuantity = model.StockQuantity;
        product.Unit = model.Unit;
        product.Category = model.Category;
        product.IsActive = model.IsActive;
        product.OfferPrice = model.OfferPrice;
        product.OfferStartDate = model.OfferStartDate?.ToUniversalTime();
        product.OfferEndDate = model.OfferEndDate?.ToUniversalTime();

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
        foreach (var file in model.NewImages)
        {
            var path = await _imageService.SaveImageAsync(file);
            if (path != null)
            {
                _context.ProductImages.Add(new ProductImage
                {
                    ProductId = product.Id,
                    ImagePath = path,
                    IsPrimary = !await _context.ProductImages.AnyAsync(i => i.ProductId == product.Id && i.IsPrimary)
                });
            }
        }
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
        var orders = await _orderRepo.GetAllAsync(page, pageSize);
        var total = await _orderRepo.GetTotalCountAsync();

        if (!string.IsNullOrEmpty(status) && Enum.TryParse<OrderStatus>(status, out var statusEnum))
            orders = orders.Where(o => o.Status == statusEnum).ToList();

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
        await _orderRepo.UpdateStatusAsync(orderId, status);
        TempData["Success"] = $"Order #{orderId} status updated to {status}.";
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

        if (await _userManager.IsLockedOutAsync(user))
            await _userManager.SetLockoutEndDateAsync(user, null);
        else
            await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);

        TempData["Success"] = "تم تحديث حالة المستخدم.";
        return RedirectToAction("Users");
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
        if (!ModelState.IsValid) return View(model);

        await _couponRepo.CreateAsync(new Coupon
        {
            Code = model.Code.ToUpper(),
            Description = model.Description,
            DiscountPercent = model.DiscountPercent,
            MaxUsageCount = model.MaxUsageCount,
            ExpirationDate = model.ExpirationDate?.ToUniversalTime(),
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
            ExpirationDate = coupon.ExpirationDate?.ToLocalTime(),
            IsActive = coupon.IsActive
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditCoupon(CouponFormViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var coupon = await _couponRepo.GetByIdAsync(model.Id);
        if (coupon == null) return NotFound();

        coupon.Code = model.Code.ToUpper();
        coupon.Description = model.Description;
        coupon.DiscountPercent = model.DiscountPercent;
        coupon.MaxUsageCount = model.MaxUsageCount;
        coupon.ExpirationDate = model.ExpirationDate?.ToUniversalTime();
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
        settings.Slogan = model.Slogan;
        settings.ShippingFee = model.ShippingFee;
        settings.WelcomeDiscountEnabled = model.WelcomeDiscountEnabled;
        settings.WelcomeDiscountPercent = model.WelcomeDiscountPercent;
        settings.ContactEmail = model.ContactEmail;
        settings.ContactPhone = model.ContactPhone;
        settings.Address = model.Address;

        if (model.LogoFile != null)
        {
            _imageService.DeleteImage(settings.LogoPath);
            settings.LogoPath = await _imageService.SaveImageAsync(model.LogoFile, "logos");
        }

        await _settingsRepo.UpdateAsync(settings);
        TempData["Success"] = "تم حفظ إعدادات الموقع.";
        return RedirectToAction("Settings");
    }
}
