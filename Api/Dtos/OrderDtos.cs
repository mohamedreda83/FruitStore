using System.ComponentModel.DataAnnotations;
using FruitStore.Models;

namespace FruitStore.Api.Dtos;

public record OrderListItemDto(
    int Id, string Status, string DeliveryType, string CustomerName, string Phone,
    decimal Total, int ItemsCount, DateTime CreatedAt);

public record OrderItemDto(
    int Id, int ProductId, string ProductName, decimal UnitPrice, decimal? OriginalPrice,
    decimal Quantity, decimal LineTotal, string? ImageUrl);

public record OrderAddressDto(string? Street, string? City, string? State, string? ZipCode, string? Country);

public record OrderCustomerDto(string? UserId, string FullName, string? Email, string Phone, bool IsGuest);

public record OrderDetailDto(
    int Id, string Status, string DeliveryType,
    OrderCustomerDto Customer, OrderAddressDto? Address,
    decimal Subtotal, decimal ShippingFee, decimal DiscountAmount, decimal WelcomeDiscountAmount, decimal Total,
    string? CouponCode, decimal? CouponDiscountPercent, string? Notes,
    List<OrderItemDto> Items, DateTime CreatedAt, DateTime? UpdatedAt,
    // wa.me link with the "your order is ready" text filled in; null when the phone number is not a valid mobile
    double? Latitude, double? Longitude, string? WhatsAppUrl);

public class UpdateOrderStatusRequest
{
    /// <summary>One of: Pending, Preparing, OutForDelivery, ReadyForPickup, Completed, Cancelled</summary>
    [Required(ErrorMessage = "الحالة مطلوبة")]
    public string Status { get; set; } = string.Empty;
}

/// <summary>Flat row used for SQL projection of order lists (enums converted to strings afterwards).</summary>
public sealed class OrderRow
{
    public int Id { get; set; }
    public OrderStatus Status { get; set; }
    public DeliveryType DeliveryType { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public int ItemsCount { get; set; }
    public DateTime CreatedAt { get; set; }
}
