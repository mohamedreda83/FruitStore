using FruitStore.Data;
using FruitStore.Interfaces;
using FruitStore.Models;
using FruitStore.Repositories;
using FruitStore.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ===================== Services =====================

// DbContext
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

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
})
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();

// Cookie settings
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.HttpOnly = true;
    options.ExpireTimeSpan = TimeSpan.FromDays(7);
    options.SlidingExpiration = true;
});

// Session for cart
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(2);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// Repositories & Services
builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<ICouponRepository, CouponRepository>();
builder.Services.AddScoped<ISiteSettingsRepository, SiteSettingsRepository>();
builder.Services.AddScoped<ICartService, CartService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<ImageService>();

// HTTP Context Accessor (needed for session-based cart)
builder.Services.AddHttpContextAccessor();

// MVC
builder.Services.AddControllersWithViews(options =>
{
    // Global anti-forgery filter is automatically applied
});

var app = builder.Build();

// ===================== Middleware =====================

if (!app.Environment.IsDevelopment())
{
    // Catch unhandled exceptions → ErrorController.HandleException()
    app.UseExceptionHandler("/Error/HandleException");
    app.UseHsts();
}
else
{
    // In development: show detailed exception page
    app.UseDeveloperExceptionPage();
}

// Handle 404, 403, 401, etc. → ErrorController.StatusCode(statusCode)
app.UseStatusCodePagesWithReExecute("/Error/{0}");

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseSession(); // Must be before UseAuthentication

app.UseAuthentication();
app.UseAuthorization();

// Error routes
app.MapControllerRoute(
    name: "error-status",
    pattern: "Error/{statusCode?}",
    defaults: new { controller = "Error", action = "StatusCode" });

app.MapControllerRoute(
    name: "error-exception",
    pattern: "Error/HandleException",
    defaults: new { controller = "Error", action = "HandleException" });

// Default routes
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// Seed database on startup
using (var scope = app.Services.CreateScope())
{
    await DbSeeder.SeedAsync(scope.ServiceProvider);
}

app.Run();
