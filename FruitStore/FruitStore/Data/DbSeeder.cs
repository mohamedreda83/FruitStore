using FruitStore.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var context = services.GetRequiredService<AppDbContext>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

        await context.Database.MigrateAsync();

        // Roles
        string[] roles = { "Admin", "Customer" };
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        // Admin user
        const string adminEmail = "admin@fruitstore.com";
        const string adminPassword = "REMOVED_ADMIN_PASSWORD";

        if (await userManager.FindByEmailAsync(adminEmail) == null)
        {
            var admin = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FirstName = "Store",
                LastName = "Admin",
                EmailConfirmed = true,
                WelcomeDiscountUsed = true
            };
            var result = await userManager.CreateAsync(admin, adminPassword);
            if (result.Succeeded)
                await userManager.AddToRoleAsync(admin, "Admin");
        }

        // Site Settings
        if (!await context.SiteSettings.AnyAsync())
        {
            context.SiteSettings.Add(new SiteSettings
            {
                SiteName = "FruitStore",
                Slogan = "Fresh from the farm to your door",
                ShippingFee = 5.00m,
                WelcomeDiscountEnabled = true,
                WelcomeDiscountPercent = 10m,
                ContactEmail = "contact@fruitstore.com",
                ContactPhone = "+1 555-000-0000",
                Address = "123 Orchard Lane, Fresh City, FC 10001"
            });
            await context.SaveChangesAsync();
        }

        // Sample products
        if (!await context.Products.AnyAsync())
        {
            var products = new List<Product>
            {
                new() { Name = "Organic Apples", Description = "Crisp and sweet organic apples, hand-picked from our orchards. Rich in fiber and antioxidants.", Price = 3.99m, StockQuantity = 200, Unit = "kg", Category = "Apples" },
                new() { Name = "Bananas", Description = "Perfectly ripe yellow bananas. Great source of potassium and energy.", Price = 1.49m, StockQuantity = 300, Unit = "kg", Category = "Tropical" },
                new() { Name = "Strawberries", Description = "Fresh, juicy strawberries bursting with sweetness. Perfect for desserts or snacking.", Price = 4.99m, StockQuantity = 150, Unit = "punnet", Category = "Berries", OfferPrice = 3.99m, OfferStartDate = DateTime.UtcNow.AddDays(-1), OfferEndDate = DateTime.UtcNow.AddDays(7) },
                new() { Name = "Mangoes", Description = "Tropical Alphonso mangoes with a rich, sweet flavour. A true tropical delight.", Price = 5.49m, StockQuantity = 100, Unit = "piece", Category = "Tropical" },
                new() { Name = "Blueberries", Description = "Premium blueberries loaded with antioxidants. Ideal for smoothies, baking, or eating fresh.", Price = 6.99m, StockQuantity = 120, Unit = "punnet", Category = "Berries" },
                new() { Name = "Oranges", Description = "Juicy Valencia oranges perfect for fresh juice or eating. High in vitamin C.", Price = 2.99m, StockQuantity = 250, Unit = "kg", Category = "Citrus" },
                new() { Name = "Grapes (Red)", Description = "Sweet seedless red grapes with a perfect balance of sweetness and tartness.", Price = 4.29m, StockQuantity = 180, Unit = "kg", Category = "Grapes", OfferPrice = 3.49m, OfferStartDate = DateTime.UtcNow, OfferEndDate = DateTime.UtcNow.AddDays(5) },
                new() { Name = "Watermelon", Description = "Large, refreshing seedless watermelons. The perfect summer fruit.", Price = 7.99m, StockQuantity = 50, Unit = "piece", Category = "Melons" },
                new() { Name = "Avocados", Description = "Creamy Hass avocados, ready to eat. Rich in healthy fats and nutrients.", Price = 2.49m, StockQuantity = 200, Unit = "piece", Category = "Tropical" },
                new() { Name = "Pineapple", Description = "Sweet golden pineapples with intense tropical flavour. Great fresh or grilled.", Price = 3.49m, StockQuantity = 80, Unit = "piece", Category = "Tropical" },
                new() { Name = "Cherries", Description = "Dark, sweet Bing cherries hand-selected for quality. Perfect for pies or snacking.", Price = 8.99m, StockQuantity = 100, Unit = "kg", Category = "Stone Fruits" },
                new() { Name = "Peaches", Description = "Sun-ripened Georgia peaches with a golden blush. Wonderfully fragrant and juicy.", Price = 3.99m, StockQuantity = 130, Unit = "kg", Category = "Stone Fruits" },
            };
            context.Products.AddRange(products);
            await context.SaveChangesAsync();
        }

        // Sample coupons
        if (!await context.Coupons.AnyAsync())
        {
            context.Coupons.AddRange(
                new Coupon { Code = "SAVE10", Description = "10% off your order", DiscountPercent = 10, MaxUsageCount = 500, ExpirationDate = DateTime.UtcNow.AddYears(1), IsActive = true },
                new Coupon { Code = "FRESH20", Description = "20% off for new customers", DiscountPercent = 20, MaxUsageCount = 100, ExpirationDate = DateTime.UtcNow.AddMonths(6), IsActive = true },
                new Coupon { Code = "FRUIT15", Description = "15% seasonal discount", DiscountPercent = 15, MaxUsageCount = 200, ExpirationDate = DateTime.UtcNow.AddMonths(3), IsActive = true }
            );
            await context.SaveChangesAsync();
        }
    }
}
