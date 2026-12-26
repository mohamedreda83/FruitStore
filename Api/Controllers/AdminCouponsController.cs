using FruitStore.Api.Dtos;
using FruitStore.Data;
using FruitStore.Interfaces;
using FruitStore.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Api.Controllers;

[Route("api/admin/coupons")]
public class AdminCouponsController : AdminApiControllerBase
{
    private readonly AppDbContext _context;
    private readonly ICouponRepository _couponRepo;

    public AdminCouponsController(AppDbContext context, ICouponRepository couponRepo)
    {
        _context = context;
        _couponRepo = couponRepo;
    }

    [HttpGet]
    public async Task<ActionResult<List<CouponDto>>> List()
    {
        var coupons = await _couponRepo.GetAllAsync();
        return coupons.Select(c => c.ToDto()).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<CouponDto>> Get(int id)
    {
        var coupon = await _couponRepo.GetByIdAsync(id);
        if (coupon == null) return NotFound();
        return coupon.ToDto();
    }

    [HttpPost]
    [ProducesResponseType(typeof(CouponDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CouponDto>> Create([FromBody] CouponRequest request)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await _context.Coupons.AnyAsync(c => c.Code == code))
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "كود الخصم موجود بالفعل.");

        var coupon = await _couponRepo.CreateAsync(new Coupon
        {
            Code = code,
            Description = request.Description ?? string.Empty,
            DiscountPercent = request.DiscountPercent,
            MaxUsageCount = request.MaxUsageCount,
            ExpirationDate = request.ExpirationDate.AsUtc(),
            IsActive = request.IsActive
        });

        return CreatedAtAction(nameof(Get), new { id = coupon.Id }, coupon.ToDto());
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CouponDto>> Update(int id, [FromBody] CouponRequest request)
    {
        var coupon = await _couponRepo.GetByIdAsync(id);
        if (coupon == null) return NotFound();

        var code = request.Code.Trim().ToUpperInvariant();
        if (await _context.Coupons.AnyAsync(c => c.Code == code && c.Id != id))
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "كود الخصم موجود بالفعل.");

        coupon.Code = code;
        coupon.Description = request.Description ?? string.Empty;
        coupon.DiscountPercent = request.DiscountPercent;
        coupon.MaxUsageCount = request.MaxUsageCount;
        coupon.ExpirationDate = request.ExpirationDate.AsUtc();
        coupon.IsActive = request.IsActive;

        await _couponRepo.UpdateAsync(coupon);
        return coupon.ToDto();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var coupon = await _couponRepo.GetByIdAsync(id);
        if (coupon == null) return NotFound();

        await _couponRepo.DeleteAsync(id);
        return NoContent();
    }
}
