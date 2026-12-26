using FruitStore.Data;
using FruitStore.Interfaces;
using FruitStore.Models;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Repositories;

public class OrderRepository : IOrderRepository
{
    private readonly AppDbContext _context;

    public OrderRepository(AppDbContext context) { _context = context; }

    public async Task<Order?> GetByIdAsync(int id, bool includeItems = true)
    {
        var query = _context.Orders.AsQueryable();
        if (includeItems)
            query = query.Include(o => o.Items).ThenInclude(i => i.Product).ThenInclude(p => p.Images);
        query = query.Include(o => o.User).Include(o => o.Coupon);
        return await query.FirstOrDefaultAsync(o => o.Id == id);
    }

    public async Task<IEnumerable<Order>> GetByUserIdAsync(string userId)
    {
        return await _context.Orders
            .Include(o => o.Items)
            .Where(o => o.UserId == userId)
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync();
    }

    public async Task<IEnumerable<Order>> GetAllAsync(int page = 1, int pageSize = 20, OrderStatus? status = null, bool paymentReview = false)
    {
        return await _context.Orders
            .Include(o => o.User)
            .Include(o => o.Items)
            .Where(o => status == null || o.Status == status)
            .Where(o => !paymentReview || o.PaymentStatus == PaymentStatus.AwaitingReview)
            .OrderByDescending(o => o.CreatedAt)
            .Skip((Math.Max(page, 1) - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();
    }

    public async Task<Order> CreateAsync(Order order)
    {
        order.CreatedAt = DateTime.UtcNow;
        _context.Orders.Add(order);
        await _context.SaveChangesAsync();
        return order;
    }

    public async Task<bool> TryUpdateStatusAsync(int orderId, OrderStatus status, params OrderStatus[] allowedFrom)
    {
        var strategy = _context.Database.CreateExecutionStrategy();
        var changed = await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _context.Database.BeginTransactionAsync();

            // The condition is part of the UPDATE, so two simultaneous cancellations
            // can't both succeed and return the stock twice.
            var query = _context.Orders.Where(o => o.Id == orderId && o.Status != OrderStatus.Cancelled);
            // A wallet order only moves forward once an admin has seen the money.
            if (status != OrderStatus.Cancelled)
                query = query.Where(o => o.PaymentMethod == PaymentMethod.Cash || o.PaymentStatus == PaymentStatus.Confirmed);
            if (allowedFrom.Length > 0) query = query.Where(o => allowedFrom.Contains(o.Status));
            var rows = await query.ExecuteUpdateAsync(s => s
                .SetProperty(o => o.Status, status)
                .SetProperty(o => o.UpdatedAt, DateTime.UtcNow));
            if (rows == 0) return false;

            if (status == OrderStatus.Cancelled)
            {
                var items = await _context.OrderItems.AsNoTracking()
                    .Where(i => i.OrderId == orderId)
                    .Select(i => new { i.ProductId, i.Quantity }).ToListAsync();
                // A free delivery won in the game goes back to its winner.
                var prize = await _context.Orders.Where(o => o.Id == orderId).Select(o => o.GameWinnerId).FirstAsync();
                if (prize != null)
                    await _context.GameWinners.Where(w => w.Id == prize && w.Used > 0)
                        .ExecuteUpdateAsync(s => s.SetProperty(w => w.Used, w => w.Used - 1));
                foreach (var item in items)
                    await _context.Products.Where(p => p.Id == item.ProductId)
                        .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, p => p.StockQuantity + item.Quantity));
            }

            await tx.CommitAsync();
            return true;
        });

        // ExecuteUpdate bypasses the change tracker; refresh a copy loaded earlier in the request.
        var tracked = _context.Orders.Local.FirstOrDefault(o => o.Id == orderId);
        if (changed && tracked != null) await _context.Entry(tracked).ReloadAsync();
        return changed;
    }

    public async Task<int> GetTotalCountAsync(OrderStatus? status = null, bool paymentReview = false) =>
        await _context.Orders.CountAsync(o => (status == null || o.Status == status) && (!paymentReview || o.PaymentStatus == PaymentStatus.AwaitingReview));

    public async Task<decimal> GetRevenueAsync() =>
        await _context.Orders.Where(o => o.Status != OrderStatus.Cancelled).SumAsync(o => (decimal?)o.Total) ?? 0m;
}
