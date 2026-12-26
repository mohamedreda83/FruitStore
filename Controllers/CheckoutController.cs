using System.Security.Claims;
using FruitStore.Data;
using FruitStore.Interfaces;
using FruitStore.Models;
using FruitStore.Services;
using FruitStore.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Controllers;

public class CheckoutController : Controller
{
    private const string LastOrderKey = "LastOrderId";

    private readonly IOrderService                _orderService;
    private readonly ICartService                 _cartService;
    private readonly ISiteSettingsRepository      _settingsRepo;
    private readonly ICouponRepository            _couponRepo;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext                 _context;
    private readonly IntegrationSettingsService   _integration;
    private readonly PaymentService               _payments;
    private readonly OrderAccess                  _access;
    private readonly GameService                  _game;

    public CheckoutController(
        IOrderService orderService, ICartService cartService,
        ISiteSettingsRepository settingsRepo, ICouponRepository couponRepo,
        UserManager<ApplicationUser> userManager, AppDbContext context,
        IntegrationSettingsService integration, PaymentService payments, OrderAccess access, GameService game)
    {
        _orderService = orderService; _cartService = cartService;
        _settingsRepo = settingsRepo; _couponRepo  = couponRepo;
        _userManager  = userManager;  _context     = context;
        _integration  = integration;  _payments    = payments;
        _access       = access;       _game        = game;
    }

    public async Task<IActionResult> Index()
    {
        var cart = _cartService.GetCart();
        if (!cart.Items.Any()) return RedirectToAction("Index", "Cart");

        var settings = await _settingsRepo.GetAsync();
        var vm = new CheckoutViewModel { Cart = cart, ShippingFee = settings.ShippingFee, IsFreeDeliveryPromoActive = settings.IsFreeDeliveryActiveNow };

        if (User.Identity?.IsAuthenticated == true)
        {
            var uid  = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var user = await _userManager.FindByIdAsync(uid);
            if (user != null)
            {
                vm.FullName = $"{user.FirstName} {user.LastName}".Trim();
                vm.Email    = user.Email         ?? "";
                vm.Phone    = user.PhoneNumber   ?? "";
            }
        }

        await ReloadLists(vm, settings);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("checkout")]
    public async Task<IActionResult> PlaceOrder(CheckoutViewModel model)
    {
        var cart = _cartService.GetCart();
        if (!cart.Items.Any()) return RedirectToAction("Index", "Cart");

        model.Cart = cart;
        var settings = await _settingsRepo.GetAsync();
        model.ShippingFee = settings.ShippingFee;
        model.IsFreeDeliveryPromoActive = settings.IsFreeDeliveryActiveNow;

        // Remove address validation errors for Pickup
        if (model.DeliveryType == DeliveryType.Pickup)
        {
            foreach (var key in new[] { "Street","City","State","ZipCode","Country" })
                ModelState.Remove(key);
        }

        if (!ModelState.IsValid)
        {
            await ReloadLists(model, settings);
            return View("Index", model);
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var (success, message, order) = await _orderService.PlaceOrderAsync(model, userId);

        if (!success)
        {
            ModelState.AddModelError("", message);
            await ReloadLists(model, settings);
            return View("Index", model);
        }

        HttpContext.Session.SetInt32(LastOrderKey, order!.Id);
        return RedirectToAction("Confirmation", new { orderId = order.Id, k = userId == null ? _access.Key(order.Id) : null });
    }

    public async Task<IActionResult> Confirmation(int orderId, string? k)
    {
        var order = await _context.Orders
            .Include(o => o.Items).ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(o => o.Id == orderId);
        if (order == null || !(IsCustomerOf(order, k) || User.IsInRole("Admin"))) return NotFound();
        ViewData["OrderKey"] = k;
        return View(order);
    }

    // Order numbers are guessable and the page shows a name, phone and address: only the customer,
    // the browser that just placed the order, or whoever holds the order's signed link may use it.
    private bool IsCustomerOf(Order order, string? key) =>
        (order.UserId != null && order.UserId == User.FindFirstValue(ClaimTypes.NameIdentifier))
        || HttpContext.Session.GetInt32(LastOrderKey) == order.Id
        || (order.UserId == null && _access.IsValid(order.Id, key));

    /// <summary>The customer transferred the money and sends the screenshot.</summary>
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("checkout")]
    public async Task<IActionResult> SubmitPayment(int orderId, string? k, string? sender, IFormFile? screenshot)
    {
        var order = await _context.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == orderId);
        if (order == null || !IsCustomerOf(order, k)) return NotFound();
        var error = await _payments.SubmitProofAsync(order, sender, screenshot);
        TempData[error == null ? "Success" : "Error"] = error ?? "وصلتنا صورة التحويل. هنراجعها ونأكّدلك.";
        return BackToOrder(order, k);
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("checkout")]
    public async Task<IActionResult> PayOnDelivery(int orderId, string? k)
    {
        var order = await _context.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == orderId);
        if (order == null || !IsCustomerOf(order, k)) return NotFound();
        var changed = await _payments.DecideAsync(orderId, PaymentDecision.Cash, null, null);
        TempData[changed ? "Success" : "Error"] = changed ? "تمام، هتدفع عند الاستلام." : "طريقة الدفع مش ممكن تتغيّر دلوقتي.";
        return BackToOrder(order, k);
    }

    private IActionResult BackToOrder(Order order, string? k) =>
        order.UserId != null && order.UserId == User.FindFirstValue(ClaimTypes.NameIdentifier)
            ? RedirectToAction("OrderDetails", "Account", new { id = order.Id })
            : RedirectToAction(nameof(Confirmation), new { orderId = order.Id, k });

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("checkout")]
    public async Task<IActionResult> ValidateCoupon(string code)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var result = await _orderService.ValidateCouponAsync(code, userId);
        return Json(result);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> LoadAddress(int addressId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();
        var addr = await _context.Addresses
            .FirstOrDefaultAsync(a => a.Id == addressId && a.UserId == userId);
        if (addr == null) return NotFound();
        return Json(new {
            fullName = addr.FullName, phone   = addr.Phone,
            street   = addr.Street,  city    = addr.City,
            state    = addr.State,   zipCode = addr.ZipCode,
            country  = addr.Country,
            latitude = addr.Latitude, longitude = addr.Longitude
        });
    }

    private async Task ReloadLists(CheckoutViewModel vm, SiteSettings settings)
    {
        vm.Wallet = await _integration.GetWalletAsync();
        if (User.Identity?.IsAuthenticated != true) return;
        vm.GamePrize = await _game.ActivePrizeAsync(User.FindFirstValue(ClaimTypes.NameIdentifier));

        var uid = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        vm.SavedAddresses   = await _context.Addresses.Where(a => a.UserId == uid)
                                  .OrderByDescending(a => a.IsDefault).ToListAsync();
        vm.AvailableCoupons = (await _couponRepo.GetAllAsync()).Where(c => c.IsValid).ToList();

        // Same rule as OrderService, so the total on the page is the total that gets charged.
        var user = await _userManager.FindByIdAsync(uid);
        if (user is { WelcomeDiscountUsed: false } && settings.WelcomeDiscountEnabled)
            vm.WelcomeDiscount = Math.Round(vm.Cart!.Subtotal * settings.WelcomeDiscountPercent / 100, 2);
    }
}
