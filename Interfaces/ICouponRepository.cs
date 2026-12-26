using FruitStore.Models;

namespace FruitStore.Interfaces;

public interface ICouponRepository
{
    Task<Coupon?> GetByCodeAsync(string code);
    Task<Coupon?> GetByIdAsync(int id);
    Task<IEnumerable<Coupon>> GetAllAsync();
    Task<Coupon> CreateAsync(Coupon coupon);
    Task<Coupon> UpdateAsync(Coupon coupon);
    Task DeleteAsync(int id);
    Task<bool> HasUserUsedCouponAsync(int couponId, string userId);
    Task RecordUsageAsync(CouponUsage usage);
    Task<bool> TryIncrementUsageCountAsync(int couponId);
}
