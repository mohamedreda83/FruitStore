using System.Text;
using System.Xml.Linq;
using FruitStore.Data;
using FruitStore.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Controllers;

/// <summary>The page that offers the Android app, and the file itself.</summary>
public class AppController(AppReleaseService apps) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index() => View(await apps.CurrentAsync());

    [HttpGet]
    public async Task<IActionResult> Download()
    {
        if (await apps.CurrentAsync() is not { } r || apps.PathOf(r) is not { } path) return RedirectToAction(nameof(Index));
        // A resumed download asks for the rest of the file; that is still one download.
        if (!Request.Headers.ContainsKey("Range")) await apps.CountAsync(r.Id);
        Response.Headers.CacheControl = "no-cache";
        return PhysicalFile(path, "application/vnd.android.package-archive", $"alfkhany-{r.VersionName}.apk", enableRangeProcessing: true);
    }

    /// <summary>Lets Android open the shop's links straight in the app.</summary>
    [HttpGet("/.well-known/assetlinks.json")]
    public async Task<IActionResult> AssetLinks()
    {
        var keys = (await apps.AllAsync()).Select(r => string.Join(':', r.Certificate.Chunk(2).Select(c => new string(c)))).Distinct().ToArray();
        if (keys.Length == 0) return Json(Array.Empty<object>());
        return Json(new[] { new { relation = new[] { "delegate_permission/common.handle_all_urls" }, target = new { @namespace = "android_app", package_name = AppReleaseService.Package, sha256_cert_fingerprints = keys } } });
    }
}

/// <summary>What search engines read.</summary>
public class SeoController(AppDbContext db, IConfiguration config) : Controller
{
    private string Site => (config["Site:Url"] is { Length: > 0 } url ? url : $"{Request.Scheme}://{Request.Host}").TrimEnd('/');

    [HttpGet("/robots.txt")]
    public ContentResult Robots() => Content($"""
        User-agent: *
        Disallow: /Admin
        Disallow: /Account
        Disallow: /Cart
        Disallow: /Checkout
        Disallow: /api/
        Disallow: /hubs/
        Disallow: /*?search=

        Sitemap: {Site}/sitemap.xml
        """, "text/plain", Encoding.UTF8);

    [HttpGet("/sitemap.xml"), ResponseCache(Duration = 3600)]
    public async Task<IActionResult> Sitemap()
    {
        XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9", image = "http://www.google.com/schemas/sitemap-image/1.1";
        var products = await db.Products.AsNoTracking().Include(p => p.Images).Where(p => p.IsActive).OrderBy(p => p.Id).Take(5000).ToListAsync();
        XElement Url(string path, DateTime? changed = null, string? picture = null) => new(ns + "url", new XElement(ns + "loc", Site + path),
            changed == null ? null : new XElement(ns + "lastmod", changed.Value.ToString("yyyy-MM-dd")),
            picture == null ? null : new XElement(image + "image", new XElement(image + "loc", Site + picture)));
        var newest = products.Count == 0 ? (DateTime?)null : products.Max(p => p.UpdatedAt ?? p.CreatedAt);
        var xml = new XElement(ns + "urlset", new XAttribute(XNamespace.Xmlns + "image", image.NamespaceName),
            Url("/", newest), Url("/Products", newest),
            products.Select(p => p.Category).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct().Select(c => Url("/Products?category=" + Uri.EscapeDataString(c), newest)),
            products.Select(p => Url($"/Products/Details/{p.Id}", p.UpdatedAt ?? p.CreatedAt, p.PrimaryImage)),
            Url("/App"), Url("/game/index.html"), Url("/Support"));
        return Content("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" + xml, "application/xml", Encoding.UTF8);
    }
}
