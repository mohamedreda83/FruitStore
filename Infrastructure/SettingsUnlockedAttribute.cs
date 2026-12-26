using System.Security.Claims;
using FruitStore.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FruitStore.Infrastructure;

/// <summary>
/// The action also needs the settings password, on top of being an admin. The website keeps the proof
/// in a cookie, the app sends it in a header; both last 15 minutes and are renewed while in use.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class SettingsUnlockedAttribute() : TypeFilterAttribute(typeof(Filter))
{
    private const string CookieName = "fs_settings";

    private class Filter(IntegrationSettingsService settings) : IAsyncAuthorizationFilter
    {
        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            var http = context.HttpContext;
            var isApi = http.Request.Path.StartsWithSegments("/api");
            var userId = http.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? http.User.FindFirstValue("sub");
            var token = isApi ? http.Request.Headers[IntegrationSettingsService.TokenHeader].ToString() : http.Request.Cookies[CookieName];

            if (await settings.IsUnlockedAsync(token, userId))
            {
                var fresh = await settings.CreateTokenAsync(userId!);
                if (isApi) http.Response.Headers[IntegrationSettingsService.TokenHeader] = fresh;
                else Remember(http, fresh);
                return;
            }

            context.Result = isApi
                ? new ObjectResult(new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "اكتب باسورد الإعدادات الأول.",
                    Extensions = { ["code"] = "settings_locked" }
                }) { StatusCode = StatusCodes.Status403Forbidden }
                : new RedirectToActionResult("Unlock", "Settings",
                    new { returnUrl = HttpMethods.IsGet(http.Request.Method) ? http.Request.Path.Value : null });
        }
    }

    public static void Remember(HttpContext http, string token) => http.Response.Cookies.Append(CookieName, token, Options(http));
    public static void Forget(HttpContext http) => http.Response.Cookies.Delete(CookieName, Options(http));

    private static CookieOptions Options(HttpContext http) => new()
    {
        HttpOnly = true, IsEssential = true, Path = "/Admin", SameSite = SameSiteMode.Strict, Secure = http.Request.IsHttps
    };
}
