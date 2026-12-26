using FruitStore.Data;
using FruitStore.Interfaces;
using FruitStore.Models;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Repositories;

public class ProductRepository : IProductRepository
{
    private readonly AppDbContext _context;

    public ProductRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Product>> GetAllAsync(bool includeInactive = false)
    {
        var query = _context.Products.Include(p => p.Images).AsQueryable();
        if (!includeInactive) query = query.Where(p => p.IsActive);
        return await query.OrderByDescending(p => p.CreatedAt).ToListAsync();
    }

    public async Task<IEnumerable<Product>> GetByCategoryAsync(string category)
    {
        return await _context.Products
            .Include(p => p.Images)
            .Where(p => p.IsActive && p.Category == category)
            .OrderBy(p => p.Name)
            .ToListAsync();
    }

    public async Task<Product?> GetByIdAsync(int id, bool includeImages = true)
    {
        var query = _context.Products.AsQueryable();
        if (includeImages) query = query.Include(p => p.Images);
        return await query.FirstOrDefaultAsync(p => p.Id == id);
    }

    public async Task<IEnumerable<string>> GetCategoriesAsync()
    {
        return await _context.Products
            .Where(p => p.IsActive && !string.IsNullOrEmpty(p.Category))
            .Select(p => p.Category)
            .Distinct()
            .OrderBy(c => c)
            .ToListAsync();
    }

    public async Task<Product> CreateAsync(Product product)
    {
        product.CreatedAt = DateTime.UtcNow;
        _context.Products.Add(product);
        await _context.SaveChangesAsync();
        return product;
    }

    public async Task<Product> UpdateAsync(Product product)
    {
        product.UpdatedAt = DateTime.UtcNow;
        _context.Products.Update(product);
        await _context.SaveChangesAsync();
        return product;
    }

    public async Task DeleteAsync(int id)
    {
        var product = await _context.Products.FindAsync(id);
        if (product != null)
        {
            product.IsActive = false;
            product.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }
    }

    public async Task<bool> ExistsAsync(int id) =>
        await _context.Products.AnyAsync(p => p.Id == id);

    public async Task<bool> ReduceStockAsync(int productId, decimal quantity)
    {
        // Optimistic concurrency-safe stock reduction
        var rows = await _context.Database.ExecuteSqlRawAsync(
            "UPDATE Products SET StockQuantity = StockQuantity - {0} WHERE Id = {1} AND StockQuantity >= {0}",
            quantity, productId);
        return rows > 0;
    }

    public async Task<IEnumerable<Product>> SearchAsync(string query)
    {
        var lower = query.ToLower();
        return await _context.Products
            .Include(p => p.Images)
            .Where(p => p.IsActive &&
                (p.Name.ToLower().Contains(lower) ||
                 p.Description.ToLower().Contains(lower) ||
                 p.Category.ToLower().Contains(lower)))
            .ToListAsync();
    }

    public async Task<int> GetTotalCountAsync(bool includeInactive = false)
    {
        var query = _context.Products.AsQueryable();
        if (!includeInactive) query = query.Where(p => p.IsActive);
        return await query.CountAsync();
    }

    public async Task<int> GetFilteredCountAsync(string? category = null, string? search = null, bool includeInactive = false)
    {
        var query = _context.Products.AsQueryable();
        if (!includeInactive) query = query.Where(p => p.IsActive);
        if (!string.IsNullOrEmpty(category)) query = query.Where(p => p.Category == category);
        if (!string.IsNullOrEmpty(search))
        {
            var lower = search.ToLower();
            query = query.Where(p => p.Name.ToLower().Contains(lower) || p.Description.ToLower().Contains(lower));
        }
        return await query.CountAsync();
    }

    public async Task<IEnumerable<Product>> GetPagedAsync(int page, int pageSize, string? category = null, string? search = null, bool includeInactive = false)
    {
        var query = _context.Products.Include(p => p.Images).AsQueryable();
        if (!includeInactive) query = query.Where(p => p.IsActive);
        if (!string.IsNullOrEmpty(category)) query = query.Where(p => p.Category == category);
        if (!string.IsNullOrEmpty(search))
        {
            var lower = search.ToLower();
            query = query.Where(p => p.Name.ToLower().Contains(lower) || p.Description.ToLower().Contains(lower));
        }
        return await query
            .OrderByDescending(p => p.CreatedAt)
            .Skip((Math.Max(page, 1) - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();
    }
}
