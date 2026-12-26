using System.Security.Claims;
using FruitStore.Infrastructure;
using FruitStore.Interfaces;
using FruitStore.Models;
using FruitStore.Services;
using FruitStore.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FruitStore.Controllers;

/// <summary>Everything here except the lock itself needs the settings password as well as an admin login.</summary>
[Authorize(Roles = "Admin"), Route("Admin/Settings")]
public class SettingsController(
    IntegrationSettingsService integration, ISiteSettingsRepository settingsRepo, ImageService images,
    UserManager<ApplicationUser> users, StoreMailer mailer, IAiChatService ai, AppReleaseService apps) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // ── The lock ────────────────────────────────────
    [HttpGet("Unlock")]
    public async Task<IActionResult> Unlock(string? returnUrl) =>
        View(new UnlockSettingsViewModel { ReturnUrl = returnUrl, FirstTime = !await integration.HasPasswordAsync() });

    [HttpPost("Unlock"), ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> Unlock(UnlockSettingsViewModel model)
    {
        model.FirstTime = !await integration.HasPasswordAsync();
        if (model.FirstTime)
        {
            // Choosing the first settings password takes the admin's own password: an open session is not enough.
            if (model.NewPassword is not { Length: >= 8 and <= 100 }) ModelState.AddModelError("", "باسورد الإعدادات 8 حروف على الأقل.");
            else if (model.NewPassword != model.ConfirmPassword) ModelState.AddModelError("", "الباسوردين مش زي بعض.");
            else if (await users.GetUserAsync(User) is not { } me || !await users.CheckPasswordAsync(me, model.Password ?? ""))
                ModelState.AddModelError("", "باسورد حسابك مش صحيح.");
            if (!ModelState.IsValid) return View(model);
            await integration.SetPasswordAsync(model.NewPassword!);
        }
        else if (!await integration.CheckPasswordAsync(model.Password))
        {
            ModelState.AddModelError("", "باسورد الإعدادات مش صحيح.");
            return View(model);
        }

        SettingsUnlockedAttribute.Remember(HttpContext, await integration.CreateTokenAsync(UserId));
        return Url.IsLocalUrl(model.ReturnUrl) ? LocalRedirect(model.ReturnUrl) : RedirectToAction(nameof(Index));
    }

    [HttpPost("Lock"), ValidateAntiForgeryToken]
    public IActionResult Lock()
    {
        SettingsUnlockedAttribute.Forget(HttpContext);
        TempData["Success"] = "الإعدادات اتقفلت.";
        return RedirectToAction("Index", "Admin");
    }

    [HttpGet("Password"), SettingsUnlocked]
    public IActionResult Password() => View(new ChangeSettingsPasswordViewModel());

    [HttpPost("Password"), ValidateAntiForgeryToken, SettingsUnlocked, EnableRateLimiting("auth")]
    public async Task<IActionResult> Password(ChangeSettingsPasswordViewModel model)
    {
        if (ModelState.IsValid && !await integration.CheckPasswordAsync(model.Current))
            ModelState.AddModelError(nameof(model.Current), "باسورد الإعدادات الحالي مش صحيح.");
        if (!ModelState.IsValid) return View(model);
        await integration.SetPasswordAsync(model.New);
        SettingsUnlockedAttribute.Remember(HttpContext, await integration.CreateTokenAsync(UserId));
        TempData["Success"] = "باسورد الإعدادات اتغيّر.";
        return RedirectToAction(nameof(Index));
    }

    // ── The shop ────────────────────────────────────
    [HttpGet(""), SettingsUnlocked]
    public async Task<IActionResult> Index()
    {
        var settings = await settingsRepo.GetAsync();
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
            Address = settings.Address,
            GoogleVerification = settings.GoogleVerification
        });
    }

    [HttpPost(""), ValidateAntiForgeryToken, SettingsUnlocked]
    public async Task<IActionResult> Index(SiteSettingsViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var settings = await settingsRepo.GetAsync();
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
        settings.GoogleVerification = VerificationCode(model.GoogleVerification);

        if (model.LogoFile != null)
        {
            var newLogo = await images.SaveImageAsync(model.LogoFile, "logos");
            if (newLogo == null)
            {
                ModelState.AddModelError(nameof(model.LogoFile), "اللوجو يجب أن يكون صورة JPG أو PNG أو WebP بحد أقصى 5 ميجابايت.");
                model.CurrentLogoPath = settings.LogoPath;
                return View(model);
            }
            images.DeleteImage(settings.LogoPath);
            settings.LogoPath = newLogo;
        }
        else if (model.RemoveLogo)
        {
            images.DeleteImage(settings.LogoPath);
            settings.LogoPath = null;
        }

        await settingsRepo.UpdateAsync(settings);
        TempData["Success"] = "تم حفظ إعدادات الموقع.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Google shows a whole meta tag to copy; people paste all of it, or only the code.</summary>
    public static string? VerificationCode(string? pasted)
    {
        var m = System.Text.RegularExpressions.Regex.Match(pasted ?? "", "content=[\"']([^\"']+)[\"']");
        var code = (m.Success ? m.Groups[1].Value : pasted ?? "").Trim();
        return code.Length is > 0 and <= 100 && code.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '=') ? code : null;
    }

    // ── The customer app ────────────────────────────
    [HttpGet("App"), SettingsUnlocked]
    public async Task<IActionResult> App() => View(await apps.AllAsync());

    [HttpPost("App"), ValidateAntiForgeryToken, SettingsUnlocked]
    public async Task<IActionResult> App(IFormFile? file, bool acceptNewKey)
    {
        if (await apps.PublishAsync(file, acceptNewKey) is { } error) TempData["Error"] = error;
        else TempData["Success"] = "التطبيق اترفع، وزرار التنزيل ظهر في الموقع.";
        return RedirectToAction(nameof(App));
    }

    [HttpPost("PublishApp"), ValidateAntiForgeryToken, SettingsUnlocked]
    public async Task<IActionResult> PublishApp(int id, bool on)
    {
        await apps.SetPublishedAsync(id, on);
        TempData["Success"] = on ? "النسخة دي بقت اللي بتنزل للعملاء." : "التطبيق اتخفى من الموقع.";
        return RedirectToAction(nameof(App));
    }

    // ── Email ───────────────────────────────────────
    [HttpGet("Email"), SettingsUnlocked]
    public async Task<IActionResult> Email()
    {
        var s = await integration.GetAsync();
        return View(WithStatus(new EmailSettingsViewModel
        {
            Enabled = s.EmailEnabled, Host = s.SmtpHost, Port = s.SmtpPort, User = s.SmtpUser, NotifyEmail = s.NotifyEmail,
            SenderName = s.SenderName ?? (await settingsRepo.GetAsync()).SiteName
        }, s));
    }

    [HttpPost("Email"), ValidateAntiForgeryToken, SettingsUnlocked]
    public async Task<IActionResult> Email(EmailSettingsViewModel model)
    {
        var s = await integration.GetAsync();
        if (ModelState.IsValid && integration.ApplyEmail(s, model) is { } error)
            ModelState.AddModelError(nameof(model.Password), error);
        if (!ModelState.IsValid) return View(WithStatus(model, s));
        await integration.SaveAsync();
        TempData["Success"] = model.Enabled ? "إعدادات الإيميل اتحفظت. ابعت رسالة تجربة علشان تتأكد." : "إعدادات الإيميل اتحفظت، والإرسال مقفول.";
        return RedirectToAction(nameof(Email));
    }

    [HttpPost("Email/Test"), ValidateAntiForgeryToken, SettingsUnlocked, EnableRateLimiting("support")]
    public async Task<IActionResult> TestEmail()
    {
        var error = await mailer.SendTestAsync(HttpContext.RequestAborted);
        TempData[error == null ? "Success" : "Error"] = error ?? "رسالة التجربة اتبعتت. بص في الإيميل اللي بيوصله الطلبات.";
        return RedirectToAction(nameof(Email));
    }

    private static EmailSettingsViewModel WithStatus(EmailSettingsViewModel m, IntegrationSettings s)
    {
        m.Password = null;
        m.HasPassword = !string.IsNullOrEmpty(s.SmtpPasswordEncrypted);
        (m.LastSentAt, m.LastErrorAt, m.LastError) = (s.LastEmailSentAt, s.LastEmailErrorAt, s.LastEmailError);
        return m;
    }

    // ── Wallet payments ─────────────────────────────
    [HttpGet("Payment"), SettingsUnlocked]
    public async Task<IActionResult> Payment()
    {
        var s = await integration.GetAsync();
        return View(new WalletSettingsViewModel { Enabled = s.WalletEnabled, Number = s.WalletNumber, Holder = s.WalletHolder, InstaPay = s.InstaPayAddress });
    }

    [HttpPost("Payment"), ValidateAntiForgeryToken, SettingsUnlocked]
    public async Task<IActionResult> Payment(WalletSettingsViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        await integration.SaveWalletAsync(model);
        TempData["Success"] = model.Enabled ? "اتحفظ. العملاء يقدروا يدفعوا بالتحويل دلوقتي." : "اتحفظ، والدفع بالتحويل مقفول.";
        return RedirectToAction(nameof(Payment));
    }

    // ── AI assistant ────────────────────────────────
    [HttpGet("Ai"), SettingsUnlocked]
    public async Task<IActionResult> Ai()
    {
        var (key, model) = await integration.GetAiAsync();
        return View(new AiSettingsViewModel { ModelName = model, HasKey = key.Length > 0 });
    }

    [HttpPost("Ai"), ValidateAntiForgeryToken, SettingsUnlocked]
    public async Task<IActionResult> Ai(AiSettingsViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.HasKey = (await integration.GetAiAsync()).Key.Length > 0;
            return View(model);
        }
        await integration.SaveAiAsync(model);
        TempData["Success"] = "إعدادات المساعد اتحفظت.";
        return RedirectToAction(nameof(Ai));
    }

    [HttpPost("Ai/Test"), ValidateAntiForgeryToken, SettingsUnlocked, EnableRateLimiting("ai")]
    public async Task<IActionResult> TestAi()
    {
        var (reply, reason) = await ai.GetReplyWithDiagnosticsAsync("قول أهلاً في جملة واحدة", "تجربة اتصال", [], HttpContext.RequestAborted);
        TempData[reply != null ? "Success" : "Error"] = reply != null ? $"المفتاح شغّال. المساعد رد: {reply}" : reason;
        return RedirectToAction(nameof(Ai));
    }
}
