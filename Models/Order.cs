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

public enum PaymentMethod
{
    Cash = 0,
    /// <summary>A transfer to the shop's own wallet or InstaPay address, checked by an admin.</summary>
    Wallet = 1
}

public enum PaymentStatus
{
    /// <summary>Paid on delivery: nothing to follow up.</summary>
    None = 0,
    AwaitingTransfer = 1,
    AwaitingReview = 2,
    Confirmed = 3,
    Rejected = 4,
    Refunded = 5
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
    public double?   ShippingLatitude  { get; set; }
    public double?   ShippingLongitude { get; set; }

    [Column(TypeName="decimal(18,2)")] public decimal  Subtotal              { get; set; }
    [Column(TypeName="decimal(18,2)")] public decimal  ShippingFee           { get; set; }
    // DiscountAmount now represents money taken off the DELIVERY FEE only (via a coupon
    // or the site-wide free-delivery promo window) — coupons no longer discount the
    // product subtotal. Kept as the same column/name to avoid an extra migration for
    // what is conceptually the same "amount subtracted before totalling" slot.
    [Column(TypeName="decimal(18,2)")] public decimal  DiscountAmount        { get; set; } = 0;
    [Column(TypeName="decimal(18,2)")] public decimal  WelcomeDiscountAmount { get; set; } = 0;
    [Column(TypeName="decimal(18,2)")] public decimal  Total                 { get; set; }

    public int?    CouponId              { get; set; }
    [MaxLength(50)] public string? CouponCode           { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal? CouponDiscountPercent { get; set; }

    /// <summary>How the free/discounted delivery on this order was granted, if any:
    /// "Coupon" (a coupon code waived the fee) or "Promo" (the site-wide free-delivery
    /// window was active). Null if delivery was charged normally.</summary>
    [MaxLength(20)] public string? FreeDeliverySource { get; set; }
    /// <summary>The game prize (GameWinner) that paid for the delivery, when the source is "Game".</summary>
    public int? GameWinnerId { get; set; }

    public OrderStatus Status { get; set; } = OrderStatus.Pending;

    [MaxLength(1000)] public string? Notes { get; set; }

    public PaymentMethod PaymentMethod { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    /// <summary>The number or InstaPay address the customer says they paid from.</summary>
    [MaxLength(100)] public string? PaymentSender { get; set; }
    /// <summary>File name inside App_Data/payment-proofs; never public.</summary>
    [MaxLength(60)] public string? PaymentProofFile { get; set; }
    [MaxLength(200)] public string? PaymentRejectReason { get; set; }
    [MaxLength(256)] public string? PaymentReviewedBy { get; set; }
    public DateTime? PaymentSubmittedAt { get; set; }
    public DateTime? PaymentReviewedAt { get; set; }

    public DateTime  CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    [ForeignKey(nameof(UserId))]   public ApplicationUser? User   { get; set; }
    [ForeignKey(nameof(CouponId))] public Coupon?          Coupon { get; set; }

    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();

    /// <summary>User may cancel only while status is Pending or Preparing</summary>
    public bool CanBeCancelledByUser =>
        Status == OrderStatus.Pending || Status == OrderStatus.Preparing;

    /// <summary>A wallet order is not prepared or delivered until its money has been seen.</summary>
    public bool IsPaymentClear => PaymentMethod == PaymentMethod.Cash || PaymentStatus == PaymentStatus.Confirmed;

    public bool CanSubmitPayment => PaymentMethod == PaymentMethod.Wallet && Status != OrderStatus.Cancelled &&
        PaymentStatus is PaymentStatus.AwaitingTransfer or PaymentStatus.Rejected;

    public bool IsRefundDue => Status == OrderStatus.Cancelled && PaymentStatus == PaymentStatus.Confirmed;
}

public class OrderItem
{
    public int Id        { get; set; }
    public int OrderId   { get; set; }
    public int ProductId { get; set; }

    [Required, MaxLength(200)] public string ProductName { get; set; } = string.Empty;

    [Column(TypeName="decimal(18,2)")] public decimal  UnitPrice     { get; set; }
    [Column(TypeName="decimal(18,2)")] public decimal? OriginalPrice { get; set; }
    [Column(TypeName="decimal(18,3)")] public decimal  Quantity  { get; set; } // supports fractional weight, e.g. 1.5 kg
    [Column(TypeName="decimal(18,2)")] public decimal  LineTotal { get; set; }

    [ForeignKey(nameof(OrderId))]   public Order   Order   { get; set; } = null!;
    [ForeignKey(nameof(ProductId))] public Product Product { get; set; } = null!;
}
