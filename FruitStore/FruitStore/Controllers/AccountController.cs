using System.Security.Claims;
using FruitStore.Data;
using FruitStore.Interfaces;
using FruitStore.Models;
using FruitStore.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Controllers;

public class AccountController : Controller
{
    private readonly UserManager<ApplicationUser>  _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly AppDbContext                  _context;
    private readonly IOrderRepository              _orderRepo;

    public AccountController(
        UserManager<ApplicationUser>  userManager,
        SignInManager<ApplicationUser> signInManager,
        AppDbContext                  context,
        IOrderRepository              orderRepo)
    {
        _userManager   = userManager;
        _signInManager = signInManager;
        _context       = context;
        _orderRepo     = orderRepo;
    }

    // ─── Login ───────────────────────────────────────

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index","Home");
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var result = await _signInManager.PasswordSignInAsync(
            model.Email, model.Password, model.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                return Redirect(model.ReturnUrl);
            return RedirectToAction("Index","Home");
        }
        ModelState.AddModelError("", result.IsLockedOut
            ? "الحساب محظور مؤقتاً. حاول لاحقاً."
            : "البريد الإلكتروني أو كلمة المرور غير صحيحة.");
        return View(model);
    }

    // ─── Register ─────────────────────────────────────

    [HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index","Home");
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = new ApplicationUser
        {
            UserName       = model.Email,
            Email          = model.Email,
            FirstName      = model.FirstName,
            LastName       = model.LastName,
            EmailConfirmed = true
        };
        var result = await _userManager.CreateAsync(user, model.Password);
        if (result.Succeeded)
        {
            await _userManager.AddToRoleAsync(user, "Customer");
            await _signInManager.SignInAsync(user, isPersistent: false);
            TempData["Success"] = "أهلاً بك! تم إنشاء حسابك بنجاح.";
            return RedirectToAction("Index","Home");
        }
        foreach (var e in result.Errors) ModelState.AddModelError("", e.Description);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction("Index","Home");
    }

    // ─── Dashboard ────────────────────────────────────

    [Authorize]
    public async Task<IActionResult> Dashboard()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var orders = await _orderRepo.GetByUserIdAsync(userId);
        ViewBag.User = await _userManager.FindByIdAsync(userId);
        return View(orders);
    }

    // ─── Profile ──────────────────────────────────────

    [Authorize, HttpGet]
    public async Task<IActionResult> Profile()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return NotFound();
        return View(new ProfileViewModel
        {
            FirstName   = user.FirstName,
            LastName    = user.LastName,
            Email       = user.Email ?? "",
            PhoneNumber = user.PhoneNumber
        });
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(ProfileViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return NotFound();
        user.FirstName   = model.FirstName;
        user.LastName    = model.LastName;
        user.PhoneNumber = model.PhoneNumber;
        user.UpdatedAt   = DateTime.UtcNow;
        await _userManager.UpdateAsync(user);
        TempData["Success"] = "تم تحديث الملف الشخصي بنجاح.";
        return RedirectToAction("Profile");
    }

    [Authorize, HttpGet]
    public IActionResult ChangePassword() => View();

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return NotFound();
        var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (result.Succeeded)
        {
            await _signInManager.RefreshSignInAsync(user);
            TempData["Success"] = "تم تغيير كلمة المرور بنجاح.";
            return RedirectToAction("Profile");
        }
        foreach (var e in result.Errors) ModelState.AddModelError("", e.Description);
        return View(model);
    }

    // ─── Orders ───────────────────────────────────────

    [Authorize]
    public async Task<IActionResult> Orders()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var orders = await _orderRepo.GetByUserIdAsync(userId);
        return View(orders);
    }

    [Authorize]
    public async Task<IActionResult> OrderDetails(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var order  = await _orderRepo.GetByIdAsync(id);
        if (order == null || (order.UserId != userId && !User.IsInRole("Admin")))
            return NotFound();
        return View(order);
    }

    /// <summary>User cancels their own order (only if Pending or Preparing)</summary>
    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelOrder(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var order  = await _orderRepo.GetByIdAsync(id);

        if (order == null || order.UserId != userId)
        {
            TempData["Error"] = "الطلب غير موجود.";
            return RedirectToAction("Orders");
        }
        if (!order.CanBeCancelledByUser)
        {
            TempData["Error"] = "لا يمكن إلغاء هذا الطلب — بدأ التحضير أو التسليم بالفعل.";
            return RedirectToAction("OrderDetails", new { id });
        }

        await _orderRepo.UpdateStatusAsync(id, OrderStatus.Cancelled);

        // Restore stock
        foreach (var item in order.Items)
            await _context.Database.ExecuteSqlRawAsync(
                "UPDATE Products SET StockQuantity = StockQuantity + {0} WHERE Id = {1}",
                item.Quantity, item.ProductId);

        TempData["Success"] = $"تم إلغاء الطلب #{id} بنجاح.";
        return RedirectToAction("Orders");
    }

    // ─── Addresses ────────────────────────────────────

    [Authorize]
    public async Task<IActionResult> Addresses()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var list   = await _context.Addresses.Where(a => a.UserId == userId).ToListAsync();
        return View(list);
    }

    [Authorize, HttpGet]
    public IActionResult AddAddress() => View(new AddressFormViewModel());

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddAddress(AddressFormViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        if (model.IsDefault)
        {
            var existing = await _context.Addresses
                .Where(a => a.UserId == userId && a.IsDefault).ToListAsync();
            existing.ForEach(a => a.IsDefault = false);
        }
        _context.Addresses.Add(new Address
        {
            UserId    = userId,
            FullName  = model.FullName,
            Phone     = model.Phone,
            Street    = model.Street,
            City      = model.City,
            State     = model.State,
            ZipCode   = model.ZipCode,
            Country   = model.Country,
            IsDefault = model.IsDefault
        });
        await _context.SaveChangesAsync();
        TempData["Success"] = "تم إضافة العنوان بنجاح.";
        return RedirectToAction("Addresses");
    }

    [Authorize, HttpGet]
    public async Task<IActionResult> EditAddress(int id)
    {
        var userId  = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var address = await _context.Addresses
            .FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId);
        if (address == null) return NotFound();
        return View(new AddressFormViewModel
        {
            Id        = address.Id,
            FullName  = address.FullName,
            Phone     = address.Phone,
            Street    = address.Street,
            City      = address.City,
            State     = address.State,
            ZipCode   = address.ZipCode,
            Country   = address.Country,
            IsDefault = address.IsDefault
        });
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditAddress(AddressFormViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var userId  = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var address = await _context.Addresses
            .FirstOrDefaultAsync(a => a.Id == model.Id && a.UserId == userId);
        if (address == null) return NotFound();
        if (model.IsDefault)
        {
            var others = await _context.Addresses
                .Where(a => a.UserId == userId && a.IsDefault && a.Id != model.Id).ToListAsync();
            others.ForEach(a => a.IsDefault = false);
        }
        address.FullName  = model.FullName;
        address.Phone     = model.Phone;
        address.Street    = model.Street;
        address.City      = model.City;
        address.State     = model.State;
        address.ZipCode   = model.ZipCode;
        address.Country   = model.Country;
        address.IsDefault = model.IsDefault;
        await _context.SaveChangesAsync();
        TempData["Success"] = "تم تحديث العنوان بنجاح.";
        return RedirectToAction("Addresses");
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAddress(int id)
    {
        var userId  = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var address = await _context.Addresses
            .FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId);
        if (address != null)
        {
            _context.Addresses.Remove(address);
            await _context.SaveChangesAsync();
            TempData["Success"] = "تم حذف العنوان.";
        }
        return RedirectToAction("Addresses");
    }
}
