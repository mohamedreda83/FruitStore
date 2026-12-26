using System.Security.Claims;
using FruitStore.Interfaces;
using FruitStore.Models;
using FruitStore.Services;
using FruitStore.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FruitStore.Controllers;

/// <summary>The contact page: common questions, and the form for a question, complaint or suggestion.</summary>
public class SupportController(
    SupportService support, ISiteSettingsRepository settings, IntegrationSettingsService integration, UserManager<ApplicationUser> users) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int? orderId)
    {
        var form = new SupportFormViewModel { OrderId = orderId, Type = orderId == null ? SupportType.Question : SupportType.Complaint };
        if (User.Identity?.IsAuthenticated == true && await users.GetUserAsync(User) is { } me)
            (form.Name, form.Phone, form.Email) = ($"{me.FirstName} {me.LastName}".Trim(), me.PhoneNumber, me.Email);
        return await PageAsync(form);
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("support")]
    public async Task<IActionResult> Index(SupportFormViewModel form)
    {
        if (string.IsNullOrWhiteSpace(form.Phone) && string.IsNullOrWhiteSpace(form.Email))
            ModelState.AddModelError(nameof(form.Phone), "اكتب رقم تليفون أو إيميل علشان نعرف نرد عليك");
        if (!Enum.IsDefined(form.Type)) form.Type = SupportType.Question;
        if (!ModelState.IsValid) return await PageAsync(form);

        if (string.IsNullOrEmpty(form.Website))
            await support.CreateAsync(form, User.FindFirstValue(ClaimTypes.NameIdentifier));
        TempData["Success"] = "رسالتك وصلتنا، وهنرد عليك في أقرب وقت.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> PageAsync(SupportFormViewModel form)
    {
        ViewBag.Settings = await settings.GetAsync();
        ViewBag.TakesTransfers = await integration.GetWalletAsync() != null;
        ViewBag.Mine = User.FindFirstValue(ClaimTypes.NameIdentifier) is { } id ? await support.ForUserAsync(id) : new List<SupportMessage>();
        return View(form);
    }
}
