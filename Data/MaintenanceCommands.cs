using System.Text.Json;
using FruitStore.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Data;

/// <summary>
/// Operator-only commands run from a terminal, never reachable from the web:
///   dotnet run -- create-admins secrets/admins.json
/// The JSON is a list of { userName, displayName, email, password }.
/// </summary>
public static class MaintenanceCommands
{
    private record AdminEntry(string UserName, string DisplayName, string Email, string Password);

    public static bool IsCommand(string[] args) => args.Length > 0 && args[0] == "create-admins";

    public static async Task<int> RunAsync(IServiceProvider services, string[] args)
    {
        if (args.Length < 2 || !File.Exists(args[1]))
        {
            Console.Error.WriteLine("Usage: create-admins <path-to-json>");
            return 1;
        }

        await DbSeeder.SeedAsync(services);
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var entries = JsonSerializer.Deserialize<List<AdminEntry>>(
            await File.ReadAllTextAsync(args[1]), new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? new();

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
