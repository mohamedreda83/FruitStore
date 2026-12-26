using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics;
using FruitStore.Api.Services;
using FruitStore.Data;
using FruitStore.Hubs;
using FruitStore.Infrastructure;
using FruitStore.Interfaces;
using FruitStore.Models;
using FruitStore.Repositories;
using FruitStore.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IO.Compression;
using System.Threading.RateLimiting;

// Number inputs always post "1.5"; the host's regional settings must not change how that is read.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("en-US");
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("en-US");

var builder = WebApplication.CreateBuilder(args);

// HTTPS-only cookies everywhere except on a developer's own machine (http://localhost).
var cookieSecurity = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;

// Uploads are capped at 10 images of 5 MB each.
const long MaxRequestBytes = 55 * 1024 * 1024;

// Don't leak server/framework identity in responses
builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = MaxRequestBytes;
});

builder.Services.Configure<IISServerOptions>(options => options.MaxRequestBodySize = MaxRequestBytes);

// ===================== Services =====================

// Cookies stay valid across app-pool recycles and redeploys. App_Data is not web-served.
builder.Services.AddDataProtection()
    .SetApplicationName("FruitStore")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys")));

// DbContext (with connection resiliency for higher load / transient network errors)
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        sqlOptions => sqlOptions.EnableRetryOnFailure(
            maxRetryCount: 5,
            maxRetryDelay: TimeSpan.FromSeconds(10),
            errorNumbersToAdd: null)));

// Identity
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 8;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.SignIn.RequireConfirmedAccount = false;
    options.User.RequireUniqueEmail = true;
    // Staff accounts may use an Arabic user name; customers always use their email.
    options.User.AllowedUserNameCharacters += "ءآأؤإئابةتثجحخدذرزسشصضطظعغفقكلمنهوىي";
})
.AddErrorDescriber<ArabicIdentityErrorDescriber>()
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();

// A blocked or demoted user loses an open session within a minute, not half an hour.
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));

// "Continue with Google" — only registered when real credentials are configured
// (Authentication:Google:ClientId / :ClientSecret, ideally via user-secrets or
// environment variables in production, never committed to source). Skipping
// registration entirely when they're absent means the site still starts and
// runs normally — the Login/Register views detect this and simply hide the
// Google button rather than showing one that would 500 on click.
// Get free credentials at https://console.cloud.google.com/apis/credentials
// (OAuth client ID → Web application → add this site's /signin-google URL
// as an authorized redirect URI).
var googleClientId = builder.Configuration["Authentication:Google:ClientId"];
var googleClientSecret = builder.Configuration["Authentication:Google:ClientSecret"];
if (!string.IsNullOrWhiteSpace(googleClientId) && !string.IsNullOrWhiteSpace(googleClientSecret))
{
    builder.Services.AddAuthentication()
        .AddGoogle(options =>
        {
            options.ClientId = googleClientId;
            options.ClientSecret = googleClientSecret;
            // Keep the external-login handshake on the same cookie scheme Identity
            // already uses, so SignInManager.GetExternalLoginInfoAsync() works as-is.
            options.SignInScheme = IdentityConstants.ExternalScheme;
            options.CallbackPath = "/signin-google";
        });
}

// Cookie settings — hardened for production HTTPS
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = cookieSecurity;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.ExpireTimeSpan = TimeSpan.FromDays(7);
    options.SlidingExpiration = true;
});

// Antiforgery cookie — hardened alongside the auth cookie
builder.Services.AddAntiforgery(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = cookieSecurity;
    options.Cookie.SameSite = SameSiteMode.Lax;
});

// Session for cart
builder.Services.AddDistributedMemoryCache();
builder.Services.AddHsts(options =>
{
    options.MaxAge = TimeSpan.FromDays(365);
    options.IncludeSubDomains = false; // runasp.net is shared hosting
});

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(2);
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = cookieSecurity;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.IsEssential = true;
});

// Repositories & Services
builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<ICouponRepository, CouponRepository>();
builder.Services.AddScoped<ISiteSettingsRepository, SiteSettingsRepository>();
builder.Services.AddScoped<ICartService, CartService>();
builder.Services.AddScoped<IWhatsAppMessageService, WhatsAppMessageService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<ImageService>();
builder.Services.AddScoped<IAdminNotificationService, AdminNotificationService>();
builder.Services.AddScoped<IntegrationSettingsService>();
builder.Services.AddScoped<StoreMailer>();
builder.Services.AddScoped<PaymentService>();
builder.Services.AddSingleton<OrderAccess>();
builder.Services.AddScoped<SupportService>();
builder.Services.AddScoped<GameService>();
builder.Services.AddScoped<AppReleaseService>();
builder.Services.AddScoped<SiteExtras>();
builder.Services.AddSingleton<EmailQueue>();
builder.Services.AddHostedService<EmailWorker>();

// Real-time admin notifications (new orders, new users, user-side errors) —
// see Hubs/AdminNotificationHub.cs and wwwroot/js/admin-notifications.js.
builder.Services.AddSignalR();

// AI shopping assistant (Gemini free tier — falls back gracefully if no key is set)
builder.Services.AddHttpClient<IAiChatService, OpenRouterChatService>();

// HTTP Context Accessor (needed for session-based cart)
builder.Services.AddHttpContextAccessor();

// Response compression — faster payloads at scale
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});
builder.Services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);

// Rate limiting — blunts flooding, brute-force login attempts, and AI-endpoint abuse
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // Baseline: generous global cap per IP across all dynamic routes
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 300,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    // Stricter: login / register — mitigates credential stuffing & brute force
    options.AddPolicy("auth", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(5),
                QueueLimit = 0
            }));

    // Placing orders / trying coupon codes
    options.AddPolicy("checkout", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(5),
                QueueLimit = 0
            }));

    // Complaints and questions
    options.AddPolicy("support", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(10),
                QueueLimit = 0
            }));

    // Finished rounds of the game: each one is replayed here. Per address, as this runs before sign-in is read; phones often share one.
    options.AddPolicy("game", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(5), QueueLimit = 0 }));

    // Stricter: AI assistant — protects the model quota/cost and the server
    options.AddPolicy("ai", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 15,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

// ===================== Admin API (for the Flutter app) =====================
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection("Jwt"));
builder.Services.AddSingleton<JwtTokenService>();

var jwtOptions = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
var jwtKeyBytes = jwtOptions.IsConfigured
    ? Encoding.UTF8.GetBytes(jwtOptions.Key)
    : RandomNumberGenerator.GetBytes(64);

builder.Services
    .AddAuthentication()
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(jwtKeyBytes),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = JwtRegisteredClaimNames.Email,
            RoleClaimType = JwtTokenService.RoleClaim
        };
        options.Events = new JwtBearerEvents
        {
            // SignalR (WebSockets) can't send an Authorization header, so the Flutter app
            // passes the JWT as ?access_token= — accepted ONLY for the /hubs paths.
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(accessToken) &&
                    context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            },

            OnTokenValidated = async context =>
            {
                var userManager = context.HttpContext.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
                var userId = context.Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub);
                var user = userId == null ? null : await userManager.FindByIdAsync(userId);
                var stamp = context.Principal?.FindFirstValue(JwtTokenService.SecurityStampClaim);

                if (user == null
                    || stamp != user.SecurityStamp
                    || await userManager.IsLockedOutAsync(user)
                    || !await userManager.IsInRoleAsync(user, "Admin"))
                {
                    context.Fail("Token is no longer valid.");
                }
            }
        };
    });

builder.Services.AddOpenApi(options =>
{
    options.ShouldInclude = api => api.RelativePath?.StartsWith("api/", StringComparison.OrdinalIgnoreCase) == true;
    options.AddDocumentTransformer<BearerSecurityTransformer>();
});

// MVC — every state-changing action explicitly opts into
// [ValidateAntiForgeryToken] at the controller level (already the case
// throughout this project), so no global filter is needed here.
builder.Services.AddControllersWithViews();

// Firebase Cloud Messaging (push to the admin phones even when the app is closed).
// Optional: if the service-account file isn't there, pushes are simply skipped and the
// site + SignalR keep working. The JSON is a SECRET — keep it outside wwwroot / Git.
var fbPath = builder.Configuration["Firebase:CredentialPath"];
if (!string.IsNullOrWhiteSpace(fbPath))
{
    var fbFull = Path.IsPathRooted(fbPath) ? fbPath : Path.Combine(builder.Environment.ContentRootPath, fbPath);
    if (File.Exists(fbFull) && FirebaseApp.DefaultInstance == null)
    {
        FirebaseApp.Create(new AppOptions { Credential = CredentialFactory.FromFile<ServiceAccountCredential>(fbFull).ToGoogleCredential() });
    }
}

var app = builder.Build();

// ===================== Middleware =====================

if (!app.Environment.IsDevelopment())
{
    app.UseWhen(
        ctx => ctx.Request.Path.StartsWithSegments("/api"),
        api => api.UseExceptionHandler(errorApp => errorApp.Run(async ctx =>
        {
            // Unhandled error reaching a customer-facing API endpoint — let the
            // admin know in real time, same as the website's /Error path does.
            var feature = ctx.Features.Get<IExceptionHandlerPathFeature>();
            var notifier = ctx.RequestServices.GetRequiredService<IAdminNotificationService>();
            await notifier.NotifyAsync(
                AdminNotificationType.UserSideError,
                "خطأ في الـ API",
                $"حدث خطأ غير متوقع أثناء معالجة طلب على: {feature?.Path ?? ctx.Request.Path}" +
                    (feature?.Error != null ? $" — {feature.Error.Message}" : ""));

            ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await ctx.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "حدث خطأ غير متوقع في الخادم."
            });
        })));

    app.UseWhen(
        ctx => !ctx.Request.Path.StartsWithSegments("/api"),
        web => web.UseExceptionHandler("/Error/HandleException"));
    app.UseHsts();
}
else
{
    // In development: show detailed exception page
    app.UseDeveloperExceptionPage();
}

// Keep website error pages; API responses retain their actual HTTP status and JSON body.
app.UseWhen(
    ctx => !ctx.Request.Path.StartsWithSegments("/api"),
    web => web.UseStatusCodePagesWithReExecute("/Error/{0}"));

app.UseResponseCompression();

// Security headers — applied to every response
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    // geolocation=(self) allows the page itself to use navigator.geolocation
    // (needed by the "My Current Location" address picker) while still
    // blocking any third-party/embedded origin from requesting it — camera,
    // microphone and payment stay fully disabled since nothing here uses them.
    headers["Cross-Origin-Opener-Policy"] = "same-origin-allow-popups";
    headers["X-Permitted-Cross-Domain-Policies"] = "none";
    // Admin data and tokens must not linger in a shared browser or proxy cache.
    if (context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/Admin"))
        headers.CacheControl = "no-store";
    headers["Permissions-Policy"] = "geolocation=(self), camera=(), microphone=(), payment=()";
    // Swagger UI (development only) ships its own inline scripts, so it is left out.
    if (!context.Request.Path.StartsWithSegments("/swagger"))
    {
        headers["Content-Security-Policy"] =
            "default-src 'self'; " +
            // Inline scripts run only with this request's nonce; there is no 'unsafe-inline',
            // so injected markup or on* attributes can't execute.
            $"script-src 'self' 'nonce-{CspNonce.Get(context)}'; " +
            // Fonts, icons and libraries are all served from this site; only map tiles come from outside.
            "style-src 'self' 'unsafe-inline'; " +
            "font-src 'self'; " +
            "img-src 'self' data: blob: https://*.tile.openstreetmap.org; " +
            "connect-src 'self' https://nominatim.openstreetmap.org; " +
            "frame-ancestors 'none'; " +
            "base-uri 'self'; " +
            // Google sign-in is a redirect chain that starts from our own page.
            "form-action 'self' https://accounts.google.com; " +
            "object-src 'none'";
    }
    await next();
});

app.UseHttpsRedirection();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/openapi/v1.json", "FruitStore Admin API v1");
        c.DocumentTitle = "FruitStore Admin API";
        c.EnablePersistAuthorization();
    });
}

// Long browser caching, so moving between pages on a phone downloads nothing again. Safe because each
// address changes with its content: ?v=<hash> on our files, a new GUID on uploads, a version bump on /lib.
app.Use((context, next) =>
{
    var path = context.Request.Path;
    var maxAge = context.Request.Query.ContainsKey("v") && (path.StartsWithSegments("/css") || path.StartsWithSegments("/js") || path.StartsWithSegments("/lib"))
                 || path.StartsWithSegments("/images/products") || path.StartsWithSegments("/images/logos") ? "31536000, immutable"
        : path.StartsWithSegments("/fonts") || path.StartsWithSegments("/lib") || path.StartsWithSegments("/img") ? "604800"
        : null;
    if (maxAge != null)
        context.Response.OnStarting(() =>
        {
            if (context.Response.StatusCode is 200 or 304)
                context.Response.Headers.CacheControl = $"public, max-age={maxAge}";
            return Task.CompletedTask;
        });
    return next();
});

app.UseRouting();

// Only for images uploaded while the site runs: the site's own files are matched above
// and served by MapStaticAssets (compressed at build time, cached by content hash).
app.UseStaticFiles();

app.UseRateLimiter();

app.UseSession(); // Must be before UseAuthentication

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets().DisableRateLimiting();

// Error routes
app.MapControllerRoute(
    name: "error-status",
    pattern: "Error/{statusCode:int?}",
    defaults: new { controller = "Error", action = "StatusCode" });

app.MapControllerRoute(
    name: "error-exception",
    pattern: "Error/HandleException",
    defaults: new { controller = "Error", action = "HandleException" });

// Default routes
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// Real-time admin notifications — only an authenticated Admin can connect
// (enforced by [Authorize] on the hub itself).
app.MapHub<AdminNotificationHub>("/hubs/admin-notifications");

if (MaintenanceCommands.IsCommand(args))
{
    using var commandScope = app.Services.CreateScope();
    return await MaintenanceCommands.RunAsync(commandScope.ServiceProvider, args);
}

// Schema, roles and the settings row
using (var scope = app.Services.CreateScope())
{
    await DbSeeder.SeedAsync(scope.ServiceProvider);
}

app.Run();
return 0;
