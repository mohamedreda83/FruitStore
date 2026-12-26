using System.Text.Json;
using FruitStore.Models;
using FruitStore.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Data;

/// <summary>
/// Operator-only commands run from a terminal, never reachable from the web:
///   dotnet run -- create-admins secrets/admins.json
/// The JSON is a list of { userName, displayName, email, password }.
///   dotnet run -- set-settings-password secrets/settings-password.txt
///   dotnet run -- reset-store secrets/admins.json secrets/settings-password.txt docs/catalog.json ERASE-EVERYTHING
/// The last one deletes every row (users, orders, products, coupons, messages, settings) and starts the
/// shop again with those admins, that settings password and that catalog. Back the database up first.
/// </summary>
public static class MaintenanceCommands
{
    private record AdminEntry(string UserName, string DisplayName, string Email, string Password);

    private record CatalogEntry(string Name, string Category, string Description, decimal Price, decimal Stock, string Unit, string Image);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static bool IsCommand(string[] args) => args.Length > 0 && args[0] is "create-admins" or "set-settings-password" or "reset-store";

    public static async Task<int> RunAsync(IServiceProvider services, string[] args)
    {
        var files = args[0] == "reset-store" ? args.Skip(1).Take(3).ToArray() : args.Skip(1).Take(1).ToArray();
        if (files.Length == 0 || !files.All(File.Exists) || (args[0] == "reset-store" && (files.Length < 3 || args.ElementAtOrDefault(4) != "ERASE-EVERYTHING")))
        {
            Console.Error.WriteLine("Missing files or confirmation. See the notes in Data/MaintenanceCommands.cs.");
            return 1;
        }

        await DbSeeder.SeedAsync(services);
        switch (args[0])
        {
            case "set-settings-password":
                await services.GetRequiredService<IntegrationSettingsService>().SetPasswordAsync(await PasswordFrom(files[0]));
                Console.WriteLine("settings password set");
                return 0;
            case "reset-store":
                return await ResetStoreAsync(services, files);
            default:
                return await CreateAdminsAsync(services, files[0]);
        }
    }

    private static async Task<string> PasswordFrom(string file)
    {
        var password = (await File.ReadAllTextAsync(file)).Trim();
        return password.Length >= 8 ? password : throw new InvalidOperationException("The settings password must be at least 8 characters.");
    }

    private static async Task<int> ResetStoreAsync(IServiceProvider services, string[] files)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var password = await PasswordFrom(files[1]);
        var catalog = JsonSerializer.Deserialize<List<CatalogEntry>>(await File.ReadAllTextAsync(files[2]), Json)!;

        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync();
            // Children first, so no foreign key is ever left pointing at nothing.
            Console.WriteLine($"order items {await db.OrderItems.ExecuteDeleteAsync()}, coupon uses {await db.CouponUsages.ExecuteDeleteAsync()}, " +
                $"orders {await db.Orders.ExecuteDeleteAsync()}, coupons {await db.Coupons.ExecuteDeleteAsync()}");
            Console.WriteLine($"images {await db.ProductImages.ExecuteDeleteAsync()}, products {await db.Products.ExecuteDeleteAsync()}, " +
                $"addresses {await db.Addresses.ExecuteDeleteAsync()}, notifications {await db.AdminNotifications.ExecuteDeleteAsync()}, " +
                $"phones {await db.AdminDevices.ExecuteDeleteAsync()}, messages {await db.SupportMessages.ExecuteDeleteAsync()}");
            Console.WriteLine($"game rounds {await db.GameRuns.ExecuteDeleteAsync()}, challenges {await db.GameChallenges.ExecuteDeleteAsync()}, " +
                $"winners {await db.GameWinners.ExecuteDeleteAsync()}, game access {await db.GameAccess.ExecuteDeleteAsync()}");
            await db.UserTokens.ExecuteDeleteAsync();
            await db.UserLogins.ExecuteDeleteAsync();
            await db.UserClaims.ExecuteDeleteAsync();
            await db.UserRoles.ExecuteDeleteAsync();
            Console.WriteLine($"users {await db.Users.ExecuteDeleteAsync()}");
            await db.IntegrationSettings.ExecuteDeleteAsync();
            await db.SiteSettings.ExecuteDeleteAsync();

            db.SiteSettings.Add(new SiteSettings());
            foreach (var p in catalog)
                db.Products.Add(new Product
                {
                    Name = p.Name, Category = p.Category, Description = p.Description, Price = p.Price, StockQuantity = p.Stock,
                    Unit = p.Unit, Images = { new ProductImage { ImagePath = p.Image, IsPrimary = true } }
                });
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        });
        Console.WriteLine($"added {catalog.Count} products");

        await services.GetRequiredService<IntegrationSettingsService>().SetPasswordAsync(password);
        return await CreateAdminsAsync(services, files[0]);
    }

    private static async Task<int> CreateAdminsAsync(IServiceProvider services, string file)
    {
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var entries = JsonSerializer.Deserialize<List<AdminEntry>>(await File.ReadAllTextAsync(file), Json) ?? new();

        // One transaction: either every listed admin exists afterwards, or nothing changed.
        var db = services.GetRequiredService<AppDbContext>();
        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync();
            foreach (var entry in entries)
            {
                if (await users.FindByNameAsync(entry.UserName) != null)
                {
                    Console.WriteLine($"exists, unchanged: {entry.UserName}");
                    continue;
                }

                var user = new ApplicationUser
                {
                    UserName = entry.UserName,
                    Email = entry.Email,
                    EmailConfirmed = true,
                    FirstName = entry.DisplayName,
                    WelcomeDiscountUsed = true
                };
                var result = await users.CreateAsync(user, entry.Password);
                if (result.Succeeded) result = await users.AddToRoleAsync(user, "Admin");
                if (!result.Succeeded)
                {
                    Console.Error.WriteLine($"failed: {entry.UserName}: " + string.Join(" ", result.Errors.Select(e => e.Description)));
                    return 1;
                }
                Console.WriteLine($"created: {entry.UserName}");
            }
            await tx.CommitAsync();
            return 0;
        });
    }
}
