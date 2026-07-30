using FruitStore.Models;

namespace FruitStore.Interfaces;

public interface IOrderRepository
{
    Task<Order?> GetByIdAsync(int id, bool includeItems = true);
    Task<IEnumerable<Order>> GetByUserIdAsync(string userId);
    Task<IEnumerable<Order>> GetAllAsync(int page = 1, int pageSize = 20);
    Task<Order> CreateAsync(Order order);
    Task<Order> UpdateStatusAsync(int orderId, OrderStatus status);
    Task<int> GetTotalCountAsync();
}
