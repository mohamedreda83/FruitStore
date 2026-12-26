using FruitStore.Models;
using FruitStore.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Controllers;

[Authorize(Roles = "Admin"), Route("Admin/Support")]
public class AdminSupportController(SupportService support) : Controller
{
    private const int PageSize = 20;

    [HttpGet("")]
    public async Task<IActionResult> Index(SupportStatus? status, int page = 1)
    {
        var query = support.Query(status);
        var total = await query.CountAsync();
        ViewBag.Status = status;
        ViewBag.TotalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        ViewBag.CurrentPage = page = Math.Clamp(page, 1, (int)ViewBag.TotalPages);
        return View(await query.Skip((page - 1) * PageSize).Take(PageSize).ToListAsync());
    }

    [HttpGet("Details/{id:int}")]
    public async Task<IActionResult> Details(int id) => await support.GetAsync(id) is { } m ? View(m) : NotFound();

    [HttpPost("Reply/{id:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Reply(int id, string? reply)
    {
        if (await support.GetAsync(id) is not { } m) return NotFound();
        if (string.IsNullOrWhiteSpace(reply) || reply.Trim().Length > 2000)
            TempData["Error"] = "اكتب رد لحد 2000 حرف.";
        else
        {
            await support.ReplyAsync(m, reply);
            TempData["Success"] = "الرد اتحفظ.";
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("Close/{id:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Close(int id)
    {
        if (await support.GetAsync(id) is not { } m) return NotFound();
        await support.CloseAsync(m);
        TempData["Success"] = "الرسالة اتقفلت.";
        return RedirectToAction(nameof(Index));
    }
}
