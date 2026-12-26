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

    public static OrderStatus[] Steps(this Order o) => o.DeliveryType == DeliveryType.Pickup
        ? [OrderStatus.Pending, OrderStatus.Preparing, OrderStatus.ReadyForPickup, OrderStatus.Completed]
        : [OrderStatus.Pending, OrderStatus.Preparing, OrderStatus.OutForDelivery, OrderStatus.Completed];
}
