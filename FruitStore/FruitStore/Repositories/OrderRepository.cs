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

    public async Task<IEnumerable<Order>> GetAllAsync(int page = 1, int pageSize = 20)
    {
        return await _context.Orders
            .Include(o => o.User)
            .Include(o => o.Items)
            .OrderByDescending(o => o.CreatedAt)
            .Skip((page - 1) * pageSize)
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

    public async Task<Order> UpdateStatusAsync(int orderId, OrderStatus status)
    {
        var order = await _context.Orders.FindAsync(orderId)
            ?? throw new KeyNotFoundException($"Order {orderId} not found");
        order.Status = status;
        order.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return order;
    }

    public async Task<int> GetTotalCountAsync() => await _context.Orders.CountAsync();
}
