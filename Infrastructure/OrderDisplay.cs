using FruitStore.Models;

namespace FruitStore.Infrastructure;

/// <summary>One place for how an order status reads and looks, on every page.</summary>
public static class OrderDisplay
{
    public static string Label(this OrderStatus s) => s switch
    {
        OrderStatus.Pending        => "قيد المراجعة",
        OrderStatus.Preparing      => "جاري التحضير",
        OrderStatus.OutForDelivery => "في الطريق",
        OrderStatus.ReadyForPickup => "جاهز للاستلام",
        OrderStatus.Completed      => "مكتمل",
        OrderStatus.Cancelled      => "ملغي",
        _                          => "غير معروف"
    };

    public static string Arabic(this SupportType t) => t switch
    {
        SupportType.Complaint  => "شكوى",
        SupportType.Suggestion => "اقتراح",
        _                      => "سؤال"
    };

    public static string Label(this SupportStatus s) => s switch
    {
        SupportStatus.New     => "جديدة",
        SupportStatus.Replied => "اترد عليها",
        _                     => "مقفولة"
    };

    public static string Css(this SupportStatus s) => s switch
    {
        SupportStatus.New     => "is-pending",
        SupportStatus.Replied => "is-done",
        _                     => "is-ready"
    };

    /// <summary>CSS modifier used with the "fs-status" class.</summary>
    public static string Css(this OrderStatus s) => s switch
    {
        OrderStatus.Pending        => "is-pending",
        OrderStatus.Preparing      => "is-preparing",
        OrderStatus.OutForDelivery => "is-moving",
        OrderStatus.ReadyForPickup => "is-ready",
        OrderStatus.Completed      => "is-done",
        _                          => "is-cancelled"
    };

    public static string Icon(this OrderStatus s) => s switch
    {
        OrderStatus.Pending        => "bi-clock",
        OrderStatus.Preparing      => "bi-basket",
        OrderStatus.OutForDelivery => "bi-truck",
        OrderStatus.ReadyForPickup => "bi-shop",
        OrderStatus.Completed      => "bi-check-lg",
        _                          => "bi-x-lg"
    };

    public static string Label(this PaymentStatus s) => s switch
    {
        PaymentStatus.AwaitingTransfer => "في انتظار التحويل",
        PaymentStatus.AwaitingReview   => "تحويل بيتراجع",
        PaymentStatus.Confirmed        => "مدفوع بالتحويل",
        PaymentStatus.Rejected         => "التحويل ما اتأكدش",
        PaymentStatus.Refunded         => "الفلوس رجعت",
        _                              => "الدفع عند الاستلام"
    };

    public static string Css(this PaymentStatus s) => s switch
    {
        PaymentStatus.AwaitingTransfer or PaymentStatus.AwaitingReview => "is-pending",
        PaymentStatus.Confirmed => "is-done",
        PaymentStatus.Rejected  => "is-cancelled",
        _                       => "is-ready"
    };

    public static OrderStatus[] Steps(this Order o) => o.DeliveryType == DeliveryType.Pickup
        ? [OrderStatus.Pending, OrderStatus.Preparing, OrderStatus.ReadyForPickup, OrderStatus.Completed]
        : [OrderStatus.Pending, OrderStatus.Preparing, OrderStatus.OutForDelivery, OrderStatus.Completed];
}
