using System.Security.Claims;
using FruitStore.Data;
using FruitStore.Interfaces;
using FruitStore.Models;
using FruitStore.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Controllers;

public class CheckoutController : Controller
{
    private readonly IOrderService                _orderService;
    private readonly ICartService                 _cartService;
    private readonly ISiteSettingsRepository      _settingsRepo;
    private readonly ICouponRepository            _couponRepo;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext                 _context;

    public CheckoutController(
        IOrderService orderService, ICartService cartService,
        ISiteSettingsRepository settingsRepo, ICouponRepository couponRepo,
        UserManager<ApplicationUser> userManager, AppDbContext context)
    {
        _orderService = orderService; _cartService = cartService;
        _settingsRepo = settingsRepo; _couponRepo  = couponRepo;
        _userManager  = userManager;  _context     = context;
    }

    public async Task<IActionResult> Index()
    {
        var cart = _cartService.GetCart();
        if (!cart.Items.Any()) return RedirectToAction("Index", "Cart");

        var settings = await _settingsRepo.GetAsync();
        var vm = new CheckoutViewModel { Cart = cart, ShippingFee = settings.ShippingFee };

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
            vm.SavedAddresses = await _context.Addresses
                .Where(a => a.UserId == uid).OrderByDescending(a => a.IsDefault).ToListAsync();

            var allCoupons    = await _couponRepo.GetAllAsync();
            vm.AvailableCoupons = allCoupons.Where(c => c.IsValid).ToList();
        }

        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> PlaceOrder(CheckoutViewModel model)
    {
        var cart = _cartService.GetCart();
        if (!cart.Items.Any()) return RedirectToAction("Index", "Cart");

        model.Cart = cart;
        var settings = await _settingsRepo.GetAsync();
        model.ShippingFee = settings.ShippingFee;

        // Remove address validation errors for Pickup
        if (model.DeliveryType == DeliveryType.Pickup)
        {
            foreach (var key in new[] { "Street","City","State","ZipCode","Country" })
                ModelState.Remove(key);
        }

        if (!ModelState.IsValid)
        {
            await ReloadLists(model);
            return View("Index", model);
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var (success, message, order) = await _orderService.PlaceOrderAsync(model, userId);

        if (!success)
        {
            ModelState.AddModelError("", message);
            await ReloadLists(model);
            return View("Index", model);
        }

        return RedirectToAction("Confirmation", new { orderId = order!.Id });
    }

    public async Task<IActionResult> Confirmation(int orderId)
    {
        var order = await _context.Orders
            .Include(o => o.Items).ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(o => o.Id == orderId);
        if (order == null) return NotFound();
        return View(order);
    }

    [HttpPost, ValidateAntiForgeryToken]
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
            country  = addr.Country
        });
    }

    private async Task ReloadLists(CheckoutViewModel vm)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            var uid = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            vm.SavedAddresses   = await _context.Addresses.Where(a => a.UserId == uid).ToListAsync();
            var all             = await _couponRepo.GetAllAsync();
            vm.AvailableCoupons = all.Where(c => c.IsValid).ToList();
        }
    }
}
