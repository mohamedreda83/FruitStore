using FruitStore.Models;

namespace FruitStore.Interfaces;

public interface IOrderRepository
{
    Task<Order?> GetByIdAsync(int id, bool includeItems = true);
    Task<IEnumerable<Order>> GetByUserIdAsync(string userId);
    Task<IEnumerable<Order>> GetAllAsync(int page = 1, int pageSize = 20, OrderStatus? status = null, bool paymentReview = false);
    Task<Order> CreateAsync(Order order);

    /// <summary>
    /// Moves the order to a new status, returning its items to stock when it becomes cancelled.
    /// False when the order is missing, already cancelled, waiting for its wallet payment, or not in one of
    /// <paramref name="allowedFrom"/> (when given).
    /// </summary>
    Task<bool> TryUpdateStatusAsync(int orderId, OrderStatus status, params OrderStatus[] allowedFrom);
    Task<int> GetTotalCountAsync(OrderStatus? status = null, bool paymentReview = false);
    Task<decimal> GetRevenueAsync();
}
