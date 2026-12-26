using FruitStore.Models;

namespace FruitStore.Interfaces;

public interface IProductRepository
{
    Task<IEnumerable<Product>> GetAllAsync(bool includeInactive = false);
    Task<IEnumerable<Product>> GetByCategoryAsync(string category);
    Task<Product?> GetByIdAsync(int id, bool includeImages = true);
    Task<IEnumerable<string>> GetCategoriesAsync();
    Task<Product> CreateAsync(Product product);
    Task<Product> UpdateAsync(Product product);
    Task DeleteAsync(int id);
    Task<bool> ExistsAsync(int id);
    Task<bool> ReduceStockAsync(int productId, decimal quantity);
    Task<IEnumerable<Product>> SearchAsync(string query);
    Task<int> GetTotalCountAsync(bool includeInactive = false);
    Task<int> GetFilteredCountAsync(string? category = null, string? search = null, bool includeInactive = false);
    Task<IEnumerable<Product>> GetPagedAsync(int page, int pageSize, string? category = null, string? search = null, bool includeInactive = false);
}
