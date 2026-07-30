using FruitStore.Models;
using FruitStore.ViewModels;

namespace FruitStore.Interfaces;

public interface IOrderService
{
    Task<(bool Success, string Message, Order? Order)> PlaceOrderAsync(CheckoutViewModel model, string? userId);
    Task<CouponValidationResult> ValidateCouponAsync(string code, string? userId);
}

public class CouponValidationResult
{
    public bool IsValid { get; set; }
    public string Message { get; set; } = string.Empty;
    public decimal DiscountPercent { get; set; }
    public int? CouponId { get; set; }
}
