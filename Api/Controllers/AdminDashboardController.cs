using FruitStore.Api.Dtos;
using FruitStore.Data;
using FruitStore.Infrastructure;
using FruitStore.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Api.Controllers;

[Route("api/admin/dashboard")]
public class AdminDashboardController : AdminApiControllerBase
{
    private readonly AppDbContext _context;

    public AdminDashboardController(AppDbContext context) => _context = context;

    [HttpGet]
    public async Task<ActionResult<DashboardDto>> Get()
    {
        var totalProducts = await _context.Products.CountAsync();
        var activeProducts = await _context.Products.CountAsync(p => p.IsActive);
        var totalOrders = await _context.Orders.CountAsync();
        var totalUsers = await _context.Users.CountAsync();

        var totalRevenue = await _context.Orders
            .Where(o => o.Status != OrderStatus.Cancelled)
            .SumAsync(o => (decimal?)o.Total) ?? 0m;

        var counts = await _context.Orders
            .GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync();

        // every status is always present (0 when there are no orders in it)
        var ordersByStatus = Enum.GetValues<OrderStatus>()
            .ToDictionary(s => s.ToString(), s => counts.FirstOrDefault(c => c.Status == s)?.Count ?? 0);

        var recentRows = await _context.Orders.AsNoTracking()
            .OrderByDescending(o => o.CreatedAt)
            .Take(5)
            .SelectRows()
            .ToListAsync();

        var lowStock = await _context.Products.AsNoTracking()
            .Include(p => p.Images)
            .Where(p => p.IsActive && p.StockQuantity <= 10)
            .OrderBy(p => p.StockQuantity)
            .Take(5)
            .ToListAsync();

        // "Today" starts at midnight in Cairo, wherever the server is.
        var today = DateTime.UtcNow.ToCairo().Date.FromCairo();
        var todayTotals = await _context.Orders
            .Where(o => o.CreatedAt >= today && o.Status != OrderStatus.Cancelled)
            .Select(o => o.Total).ToListAsync();
        var unread = await _context.AdminNotifications.CountAsync(n => !n.IsRead);

        return new DashboardDto(
            totalProducts, activeProducts, totalOrders,
            ordersByStatus[nameof(OrderStatus.Pending)], totalUsers, totalRevenue,
            ordersByStatus,
            recentRows.Select(r => r.ToDto()).ToList(),
            lowStock.Select(p => p.ToDto(Request)).ToList(),
            todayTotals.Count, todayTotals.Sum(), unread,
            await _context.SupportMessages.CountAsync(m => m.Status == SupportStatus.New));
    }
}
