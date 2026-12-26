using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using FruitStore.Data;
using FruitStore.Models;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Services;

/// <summary>What every page needs to know about the app and the game, read once per request.</summary>
public partial class SiteExtras(AppDbContext db, AppReleaseService apps, IHttpContextAccessor http, IConfiguration config)
{
    [GeneratedRegex(@"AlfkhanyApp/(\d{1,9})")] private static partial Regex AppAgent();
    private AppRelease? _release;
    private bool _read;
    private bool? _gameOpen;

    /// <summary>The version of our Android app showing this page, or null in a normal browser.</summary>
    public int? AppVersion => AppAgent().Match(http.HttpContext?.Request.Headers.UserAgent.ToString() ?? "") is { Success: true } m ? int.Parse(m.Groups[1].Value) : null;

    public async Task<AppRelease?> ReleaseAsync()
    {
        if (!_read) (_release, _read) = (await apps.CurrentAsync(), true);
        return _release;
    }
    /// <summary>Offer the app in a browser.</summary>
    public async Task<bool> OfferAppAsync() => AppVersion == null && await ReleaseAsync() != null;
    /// <summary>Inside the app, when a newer one is out.</summary>
    public async Task<bool> UpdateReadyAsync() => AppVersion is { } v && await ReleaseAsync() is { } r && r.VersionCode > v;

    public async Task<bool> GameOpenAsync() => _gameOpen ??= await db.GameSettings.AsNoTracking().OrderBy(s => s.Id).Select(s => (bool?)s.Open).FirstOrDefaultAsync() ?? true;

    // ── Search engines ──────────────────────────────
    public string SiteUrl => (config["Site:Url"] is { Length: > 0 } url ? url : $"{http.HttpContext!.Request.Scheme}://{http.HttpContext.Request.Host}").TrimEnd('/');
    public string Absolute(string? path) => string.IsNullOrEmpty(path) ? SiteUrl + "/icons/icon-512x512.png" : path.StartsWith("http") ? path : SiteUrl + path;

    // "<" and "&" come out escaped, so product text can't close the script tag it is written in.
    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All) };
    public static string ToJsonLd(object data) => JsonSerializer.Serialize(data, Json);

    public string ShopJsonLd(SiteSettings s)
    {
        var shop = new Dictionary<string, object?>
        {
            ["@type"] = "GroceryStore", ["@id"] = SiteUrl + "/#shop", ["name"] = s.SiteName, ["alternateName"] = new[] { "الفكهاني العبد", "محل فكهاني العبد", "Fakahany El Abd", "Alfkhany" },
            ["url"] = SiteUrl + "/", ["description"] = s.Slogan, ["logo"] = SiteUrl + "/icons/icon-512x512.png", ["image"] = SiteUrl + "/icons/icon-512x512.png",
            ["currenciesAccepted"] = "EGP", ["areaServed"] = "EG", ["priceRange"] = "ج.م"
        };
        if (!string.IsNullOrWhiteSpace(s.ContactPhone)) shop["telephone"] = s.ContactPhone;
        if (!string.IsNullOrWhiteSpace(s.ContactEmail)) shop["email"] = s.ContactEmail;
        if (!string.IsNullOrWhiteSpace(s.Address)) shop["address"] = new Dictionary<string, object?> { ["@type"] = "PostalAddress", ["streetAddress"] = s.Address, ["addressCountry"] = "EG" };
        var site = new Dictionary<string, object?>
        {
            ["@type"] = "WebSite", ["@id"] = SiteUrl + "/#site", ["name"] = s.SiteName, ["url"] = SiteUrl + "/", ["inLanguage"] = "ar-EG", ["publisher"] = new Dictionary<string, object?> { ["@id"] = SiteUrl + "/#shop" }
        };
        return ToJsonLd(new Dictionary<string, object?> { ["@context"] = "https://schema.org", ["@graph"] = new[] { shop, site } });
    }

    public string ProductJsonLd(Product p, SiteSettings s)
    {
        var url = $"{SiteUrl}/Products/Details/{p.Id}";
        var product = new Dictionary<string, object?>
        {
            ["@type"] = "Product", ["name"] = p.Name, ["description"] = string.IsNullOrWhiteSpace(p.Description) ? $"{p.Name} من {s.SiteName}" : p.Description, ["category"] = p.Category, ["image"] = p.Images.Count == 0 ? new[] { Absolute(null) } : p.Images.Select(i => Absolute(i.ImagePath)).ToArray(),
            ["offers"] = new Dictionary<string, object?>
            {
                ["@type"] = "Offer", ["url"] = url, ["priceCurrency"] = "EGP", ["price"] = p.EffectivePrice.ToString("0.##"),
                ["availability"] = "https://schema.org/" + (p.StockQuantity > 0 ? "InStock" : "OutOfStock"), ["seller"] = new Dictionary<string, object?> { ["@id"] = SiteUrl + "/#shop" }
            }
        };
        object Step(int n, string name, string item) => new Dictionary<string, object?> { ["@type"] = "ListItem", ["position"] = n, ["name"] = name, ["item"] = item };
        var trail = new Dictionary<string, object?> { ["@type"] = "BreadcrumbList", ["itemListElement"] = new[] { Step(1, "الرئيسية", SiteUrl + "/"), Step(2, "المنتجات", SiteUrl + "/Products"), Step(3, p.Name, url) } };
        return ToJsonLd(new Dictionary<string, object?> { ["@context"] = "https://schema.org", ["@graph"] = new[] { product, trail } });
    }
}
