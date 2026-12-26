using System.Security.Claims;
using FruitStore.Data;
using FruitStore.Interfaces;
using FruitStore.Models;
using FruitStore.Services;
using FruitStore.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FruitStore.Controllers;

public class AccountController : Controller
{
    private readonly UserManager<ApplicationUser>  _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly AppDbContext                  _context;
    private readonly IOrderRepository              _orderRepo;
    private readonly IAdminNotificationService      _notifier;

    public AccountController(
        UserManager<ApplicationUser>  userManager,
        SignInManager<ApplicationUser> signInManager,
        AppDbContext                  context,
        IOrderRepository              orderRepo,
        IAdminNotificationService      notifier)
    {
        _userManager   = userManager;
        _signInManager = signInManager;
        _context       = context;
        _orderRepo     = orderRepo;
        _notifier      = notifier;
    }

    // ─── Login ───────────────────────────────────────

    [HttpGet]
    public async Task<IActionResult> Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index","Home");
        ViewBag.ExternalLogins = await _signInManager.GetExternalAuthenticationSchemesAsync();
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        ViewBag.ExternalLogins = await _signInManager.GetExternalAuthenticationSchemesAsync();
        if (!ModelState.IsValid) return View(model);
        var result = await _signInManager.PasswordSignInAsync(
            model.Email.Trim(), model.Password, model.RememberMe || InApp, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                return Redirect(model.ReturnUrl);
            return RedirectToAction("Index","Home");
        }
        ModelState.AddModelError("", result.IsLockedOut
            ? "الحساب محظور مؤقتاً. حاول لاحقاً."
            : "بيانات الدخول غير صحيحة.");
        return View(model);
    }

    // ─── Register ─────────────────────────────────────

    [HttpGet]
    public async Task<IActionResult> Register()
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index","Home");
        ViewBag.ExternalLogins = await _signInManager.GetExternalAuthenticationSchemesAsync();
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> Register(RegisterViewModel model, string? returnUrl = null)
    {
        ViewBag.ExternalLogins = await _signInManager.GetExternalAuthenticationSchemesAsync();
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
            await _signInManager.SignInAsync(user, isPersistent: InApp);

            await _notifier.NotifyAsync(
                AdminNotificationType.NewUser,
                "مستخدم جديد",
                $"انضم مستخدم جديد: {user.FirstName} {user.LastName} ({user.Email})",
                "/Admin/Users");

            TempData["Success"] = "أهلاً بك! تم إنشاء حسابك بنجاح.";
            return LocalRedirectOrHome(returnUrl);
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

    // ─── External login (Google) ──────────────────────
    // Standard ASP.NET Core Identity external-login handshake:
    //   1) ExternalLogin issues a Challenge to the Google handler (redirects the
    //      browser to Google's own consent screen — we never see the user's
    //      Google password, only what Google hands back afterward).
    //   2) Google redirects back to /signin-google, which the Google handler
    //      itself intercepts and turns into external-login info on our side,
    //      then redirects here to ExternalLoginCallback to finish the flow.
    //   3) From here: if this Google account is already linked to a user, sign
    //      them in directly. If not, but a local account already exists with the
    //      same (Google-verified) email, link this Google login to that existing
    //      account instead of creating a duplicate. Otherwise create a brand new
    //      account from the Google profile — this is what makes "Continue with
    //      Google" work as both login (existing users) and registration (new
    //      users) from a single button, as requested.

    [HttpGet, EnableRateLimiting("auth")]
    public async Task<IActionResult> ExternalLogin(string provider, string? returnUrl = null)
    {
        // Defensive check: if this action is ever hit with Google not actually
        // configured (e.g. a cached page showing the button before the site was
        // redeployed with real credentials), fail with a clear message instead
        // of a confusing silent redirect loop.
        var schemeProvider = HttpContext.RequestServices
            .GetRequiredService<Microsoft.AspNetCore.Authentication.IAuthenticationSchemeProvider>();
        var scheme = await schemeProvider.GetSchemeAsync(provider);
        if (scheme == null)
        {
            TempData["Error"] = "تسجيل الدخول عبر Google غير مُفعّل حالياً على هذا الموقع.";
            return RedirectToAction("Login", new { returnUrl });
        }

        var redirectUrl = Url.Action("ExternalLoginCallback", "Account", new { returnUrl });
        var properties = _signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
        return Challenge(properties, provider);
    }

    [HttpGet]
    public async Task<IActionResult> ExternalLoginCallback(string? returnUrl = null, string? remoteError = null)
    {
        if (!string.IsNullOrEmpty(remoteError))
        {
            // remoteError comes straight from Google (e.g. "access_denied" if the
            // person cancelled, or a redirect_uri_mismatch-style message if the
            // Authorized redirect URI in Google Cloud Console doesn't exactly
            // match this site's /signin-google URL). Surfacing it directly saves
            // a lot of guessing when something's misconfigured.
            TempData["Error"] = $"تعذّر تسجيل الدخول عبر Google: {remoteError}";
            return RedirectToAction("Login", new { returnUrl });
        }

        var info = await _signInManager.GetExternalLoginInfoAsync();
        if (info == null)
        {
            TempData["Error"] = "تعذّر الحصول على بيانات الحساب من Google.";
            return RedirectToAction("Login", new { returnUrl });
        }

        // Case 1: this exact Google account is already linked to a local user —
        // sign them straight in. isPersistent:true mirrors "تذكّرني" for the
        // password flow, since there's no separate checkbox in the OAuth redirect.
        var signInResult = await _signInManager.ExternalLoginSignInAsync(
            info.LoginProvider, info.ProviderKey, isPersistent: true, bypassTwoFactor: true);

        if (signInResult.Succeeded)
        {
            return LocalRedirectOrHome(returnUrl);
        }

        if (signInResult.IsLockedOut)
        {
            TempData["Error"] = "الحساب محظور مؤقتاً. حاول لاحقاً.";
            return RedirectToAction("Login", new { returnUrl });
        }

        // Case 2 / 3: no existing link for this Google account. We need an email
        // from Google to either match an existing account or create a new one.
        var email = info.Principal.FindFirstValue(ClaimTypes.Email);
        if (string.IsNullOrWhiteSpace(email))
        {
            TempData["Error"] = "لم يتمكن Google من مشاركة بريدك الإلكتروني. يرجى المحاولة بحساب آخر أو التسجيل بالبريد وكلمة المرور.";
            return RedirectToAction("Login", new { returnUrl });
        }

        var existingUser = await _userManager.FindByEmailAsync(email);
        if (existingUser != null)
        {
            // Case 2: a local account already exists for this email (created via
            // the normal password form, or a previous Google sign-in under a
            // different provider). Link this Google login to it so future
            // "Continue with Google" clicks sign straight in, then sign in now.
            // Staff accounts are never linked this way.
            if (await _userManager.IsInRoleAsync(existingUser, "Admin")
                || await _userManager.IsLockedOutAsync(existingUser))
            {
                TempData["Error"] = "لا يمكن الدخول إلى هذا الحساب عبر Google.";
                return RedirectToAction("Login", new { returnUrl });
            }
            var linkResult = await _userManager.AddLoginAsync(existingUser, info);
            if (!linkResult.Succeeded)
            {
                TempData["Error"] = "هذا البريد الإلكتروني مرتبط بحساب موجود بالفعل. سجّل الدخول بكلمة المرور لربط حساب Google.";
                return RedirectToAction("Login", new { returnUrl });
            }

            // The site doesn't verify emails at registration, so whoever set the current
            // password may not own this address — Google just proved who does. Drop that
            // password and end its sessions; the owner can set a new one from the profile.
            if (await _userManager.HasPasswordAsync(existingUser))
            {
                await _userManager.RemovePasswordAsync(existingUser);
                await _userManager.UpdateSecurityStampAsync(existingUser);
                TempData["Success"] = "تم ربط حسابك بـ Google. يمكنك تعيين كلمة مرور جديدة من الملف الشخصي.";
            }
            await _signInManager.SignInAsync(existingUser, isPersistent: true);
            return LocalRedirectOrHome(returnUrl);
        }

        // Case 3: brand new customer — create an account from the Google profile.
        // It has no password until the person sets one from their profile.
        var firstName = info.Principal.FindFirstValue(ClaimTypes.GivenName);
        var lastName  = info.Principal.FindFirstValue(ClaimTypes.Surname);
        if (string.IsNullOrWhiteSpace(firstName) && string.IsNullOrWhiteSpace(lastName))
        {
            var fullName = info.Principal.FindFirstValue(ClaimTypes.Name) ?? email.Split('@')[0];
            var parts = fullName.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            firstName = parts.ElementAtOrDefault(0) ?? fullName;
            lastName  = parts.ElementAtOrDefault(1) ?? "";
        }

        var newUser = new ApplicationUser
        {
            UserName       = email,
            Email          = email,
            FirstName      = firstName ?? "",
            LastName       = lastName ?? "",
            // Google already verifies account ownership of this address before
            // ever handing it to us, so it's safe to treat it as confirmed —
            // consistent with how the password-registration flow already does
            // this (EmailConfirmed = true) since the site has no email sender configured.
            EmailConfirmed = true
        };

        var createResult = await _userManager.CreateAsync(newUser);
        if (!createResult.Succeeded)
        {
            TempData["Error"] = string.Join(" ", createResult.Errors.Select(e => e.Description));
            return RedirectToAction("Login", new { returnUrl });
        }

        await _userManager.AddToRoleAsync(newUser, "Customer");
        await _userManager.AddLoginAsync(newUser, info);
        await _signInManager.SignInAsync(newUser, isPersistent: true);
        await _notifier.NotifyAsync(
            AdminNotificationType.NewUser,
            "مستخدم جديد",
            $"انضم مستخدم جديد: {newUser.FirstName} {newUser.LastName} ({newUser.Email})",
            "/Admin/Users");

        TempData["Success"] = "أهلاً بك! تم إنشاء حسابك بنجاح عبر Google.";
        return LocalRedirectOrHome(returnUrl);
    }

    /// <summary>In our Android app people stay signed in, as in any app.</summary>
    private bool InApp => Request.Headers.UserAgent.ToString().Contains("AlfkhanyApp/");

    private IActionResult LocalRedirectOrHome(string? returnUrl)
    {
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);
        return RedirectToAction("Index", "Home");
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
    public async Task<IActionResult> ChangePassword()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return NotFound();
        return View(new ChangePasswordViewModel { HasPassword = await _userManager.HasPasswordAsync(user) });
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return NotFound();
        model.HasPassword = await _userManager.HasPasswordAsync(user);
        if (model.HasPassword && string.IsNullOrEmpty(model.CurrentPassword))
            ModelState.AddModelError(nameof(model.CurrentPassword), "كلمة المرور الحالية مطلوبة");
        if (!ModelState.IsValid) return View(model);
        var result = model.HasPassword
            ? await _userManager.ChangePasswordAsync(user, model.CurrentPassword!, model.NewPassword)
            : await _userManager.AddPasswordAsync(user, model.NewPassword);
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
    public async Task<IActionResult> CancelOrder(int id, [FromServices] PaymentService payments)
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

        // Also puts the items back in stock.
        if (!await _orderRepo.TryUpdateStatusAsync(id, OrderStatus.Cancelled,
                OrderStatus.Pending, OrderStatus.Preparing))
        {
            TempData["Error"] = "تغيّرت حالة الطلب ولم يعد إلغاؤه ممكناً.";
            return RedirectToAction("OrderDetails", new { id });
        }

        var refund = await payments.WarnIfRefundDueAsync((await _orderRepo.GetByIdAsync(id))!);
        TempData["Success"] = $"تم إلغاء الطلب #{id} بنجاح." + (refund ? " هنراجع التحويل ونرجّعلك المبلغ." : "");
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
            ZipCode   = model.ZipCode ?? "",
            Country   = model.Country,
            Latitude  = model.Latitude,
            Longitude = model.Longitude,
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
            Latitude  = address.Latitude,
            Longitude = address.Longitude,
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
        address.ZipCode   = model.ZipCode ?? "";
        address.Country   = model.Country;
        address.Latitude  = model.Latitude;
        address.Longitude = model.Longitude;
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
