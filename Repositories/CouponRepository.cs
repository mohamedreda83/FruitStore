using FruitStore.Data;
using FruitStore.Interfaces;
using FruitStore.Models;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Repositories;

public class CouponRepository : ICouponRepository
{
    private readonly AppDbContext _context;

    public CouponRepository(AppDbContext context) { _context = context; }

    public async Task<Coupon?> GetByCodeAsync(string code) =>
        await _context.Coupons.Include(c => c.Usages).FirstOrDefaultAsync(c => c.Code == code.ToUpper());

    public async Task<Coupon?> GetByIdAsync(int id) =>
        await _context.Coupons.Include(c => c.Usages).FirstOrDefaultAsync(c => c.Id == id);

    public async Task<IEnumerable<Coupon>> GetAllAsync() =>
        await _context.Coupons.Include(c => c.Usages).OrderByDescending(c => c.CreatedAt).ToListAsync();

    public async Task<Coupon> CreateAsync(Coupon coupon)
    {
        coupon.Code = coupon.Code.ToUpper();
        coupon.CreatedAt = DateTime.UtcNow;
        _context.Coupons.Add(coupon);
        await _context.SaveChangesAsync();
        return coupon;
    }

    public async Task<Coupon> UpdateAsync(Coupon coupon)
    {
        coupon.Code = coupon.Code.ToUpper();
        coupon.UpdatedAt = DateTime.UtcNow;
        _context.Coupons.Update(coupon);
        await _context.SaveChangesAsync();
        return coupon;
    }

    public async Task DeleteAsync(int id)
    {
        var coupon = await _context.Coupons.FindAsync(id);
        if (coupon != null)
        {
            _context.Coupons.Remove(coupon);
            await _context.SaveChangesAsync();
        }
    }

    public async Task<bool> HasUserUsedCouponAsync(int couponId, string userId) =>
        await _context.CouponUsages.AnyAsync(cu => cu.CouponId == couponId && cu.UserId == userId);

    public async Task RecordUsageAsync(CouponUsage usage)
    {
        usage.UsedAt = DateTime.UtcNow;
        _context.CouponUsages.Add(usage);
        await _context.SaveChangesAsync();
    }

    /// <summary>False when the last allowed use was taken by someone else in the meantime.</summary>
    public async Task<bool> TryIncrementUsageCountAsync(int couponId) =>
        await _context.Coupons
            .Where(c => c.Id == couponId && c.UsedCount < c.MaxUsageCount)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.UsedCount, c => c.UsedCount + 1)) > 0;
}
