using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FruitStore.Models;

public enum OrderStatus
{
    Pending,
    Preparing,
    OutForDelivery,
    ReadyForPickup,
    Completed,
    Cancelled
}

public enum DeliveryType
{
    Delivery = 0,
    Pickup   = 1
}

public class Order
{
    public int Id { get; set; }

    public string? UserId     { get; set; }
    public string? GuestEmail { get; set; }
    public string? GuestPhone { get; set; }

    // ── Delivery type (no migration needed — defaults to 0=Delivery for old rows)
    public DeliveryType DeliveryType { get; set; } = DeliveryType.Delivery;

    [MaxLength(100)]
    public string ShippingFullName { get; set; } = string.Empty;

    [MaxLength(20)]
    public string ShippingPhone { get; set; } = string.Empty;

    // All address fields are NULLABLE — required only for Delivery, enforced in service
    [MaxLength(200)] public string? ShippingStreet  { get; set; }
    [MaxLength(100)] public string? ShippingCity    { get; set; }
    [MaxLength(100)] public string? ShippingState   { get; set; }
    [MaxLength(20)]  public string? ShippingZipCode { get; set; }
    [MaxLength(100)] public string? ShippingCountry { get; set; }

    [Column(TypeName="decimal(18,2)")] public decimal  Subtotal              { get; set; }
    [Column(TypeName="decimal(18,2)")] public decimal  ShippingFee           { get; set; }
    [Column(TypeName="decimal(18,2)")] public decimal  DiscountAmount        { get; set; } = 0;
    [Column(TypeName="decimal(18,2)")] public decimal  WelcomeDiscountAmount { get; set; } = 0;
    [Column(TypeName="decimal(18,2)")] public decimal  Total                 { get; set; }

    public int?    CouponId              { get; set; }
    [MaxLength(50)] public string? CouponCode           { get; set; }
    public decimal? CouponDiscountPercent { get; set; }

    public OrderStatus Status { get; set; } = OrderStatus.Pending;

    [MaxLength(1000)] public string? Notes { get; set; }

    public DateTime  CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    [ForeignKey(nameof(UserId))]   public ApplicationUser? User   { get; set; }
    [ForeignKey(nameof(CouponId))] public Coupon?          Coupon { get; set; }

    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();

    /// <summary>User may cancel only while status is Pending or Preparing</summary>
    public bool CanBeCancelledByUser =>
        Status == OrderStatus.Pending || Status == OrderStatus.Preparing;
}

public class OrderItem
{
    public int Id        { get; set; }
    public int OrderId   { get; set; }
    public int ProductId { get; set; }

    [Required, MaxLength(200)] public string ProductName { get; set; } = string.Empty;

    [Column(TypeName="decimal(18,2)")] public decimal  UnitPrice     { get; set; }
    [Column(TypeName="decimal(18,2)")] public decimal? OriginalPrice { get; set; }
    public int Quantity { get; set; }
    [Column(TypeName="decimal(18,2)")] public decimal  LineTotal { get; set; }

    [ForeignKey(nameof(OrderId))]   public Order   Order   { get; set; } = null!;
    [ForeignKey(nameof(ProductId))] public Product Product { get; set; } = null!;
}
