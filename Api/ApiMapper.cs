using FruitStore.Api.Dtos;
using FruitStore.Models;

namespace FruitStore.Api;

public static class ApiMapper
{
    public static ProductImageDto ToDto(this ProductImage i, HttpRequest request) =>
        new(i.Id, i.ImagePath, request.ToAbsoluteUrl(i.ImagePath)!, i.IsPrimary, i.SortOrder);

    public static ProductDto ToDto(this Product p, HttpRequest request)
    {
        var images = p.Images
            .OrderByDescending(i => i.IsPrimary).ThenBy(i => i.SortOrder).ThenBy(i => i.Id)
            .Select(i => i.ToDto(request))
            .ToList();

        return new ProductDto(
            p.Id, p.Name, p.Description, p.Price, p.StockQuantity, p.Unit, p.Category, p.IsActive,
            p.OfferPrice, p.OfferStartDate.AsUtc(), p.OfferEndDate.AsUtc(),
            p.HasActiveOffer, p.EffectivePrice,
            images.FirstOrDefault()?.Url, images,
            p.CreatedAt.AsUtc(), p.UpdatedAt.AsUtc());
    }

    public static IQueryable<OrderRow> SelectRows(this IQueryable<Order> query) =>
        query.Select(o => new OrderRow
        {
            Id = o.Id,
            Status = o.Status,
            DeliveryType = o.DeliveryType,
            CustomerName = o.ShippingFullName,
            Phone = o.ShippingPhone,
            Total = o.Total,
            ItemsCount = o.Items.Count,
            PaymentMethod = o.PaymentMethod,
            PaymentStatus = o.PaymentStatus,
            CreatedAt = o.CreatedAt
        });

    public static OrderListItemDto ToDto(this OrderRow r) =>
        new(r.Id, r.Status.ToString(), r.DeliveryType.ToString(), r.CustomerName, r.Phone,
            r.Total, r.ItemsCount, r.CreatedAt.AsUtc(), r.PaymentMethod.ToString(), r.PaymentStatus.ToString());

    public static OrderDetailDto ToDetailDto(this Order o, HttpRequest request, string? whatsAppUrl = null)
    {
        var customer = new OrderCustomerDto(
            o.UserId, o.ShippingFullName, o.User?.Email ?? o.GuestEmail, o.ShippingPhone, o.UserId == null);

        var address = o.DeliveryType == DeliveryType.Delivery
            ? new OrderAddressDto(o.ShippingStreet, o.ShippingCity, o.ShippingState, o.ShippingZipCode, o.ShippingCountry)
            : null;

        var items = o.Items
            .Select(i => new OrderItemDto(
                i.Id, i.ProductId, i.ProductName, i.UnitPrice, i.OriginalPrice, i.Quantity, i.LineTotal,
                request.ToAbsoluteUrl(i.Product?.PrimaryImage)))
            .ToList();

        return new OrderDetailDto(
            o.Id, o.Status.ToString(), o.DeliveryType.ToString(), customer, address,
            o.Subtotal, o.ShippingFee, o.DiscountAmount, o.WelcomeDiscountAmount, o.Total,
            o.CouponCode, o.CouponDiscountPercent, o.Notes,
            items, o.CreatedAt.AsUtc(), o.UpdatedAt.AsUtc(),
            (double?)o.ShippingLatitude, (double?)o.ShippingLongitude, whatsAppUrl,
            new OrderPaymentDto(o.PaymentMethod.ToString(), o.PaymentStatus.ToString(), o.PaymentSender, o.PaymentProofFile != null,
                o.PaymentRejectReason, o.PaymentSubmittedAt.AsUtc(), o.PaymentReviewedAt.AsUtc(), o.PaymentReviewedBy, o.IsRefundDue));
    }

    public static UserDto ToDto(this ApplicationUser u, IEnumerable<string> roles) =>
        new(u.Id, u.FirstName, u.LastName, $"{u.FirstName} {u.LastName}".Trim(),
            u.Email, u.PhoneNumber, roles.ToList(),
            u.LockoutEnd.HasValue && u.LockoutEnd.Value > DateTimeOffset.UtcNow,
            u.CreatedAt.AsUtc(), u.UserName);

    public static AdminUserDto ToAdminDto(this ApplicationUser u) =>
        new(u.Id, u.Email ?? string.Empty, u.FirstName, u.LastName, $"{u.FirstName} {u.LastName}".Trim(), u.PhoneNumber);

    public static CouponDto ToDto(this Coupon c) =>
        new(c.Id, c.Code, c.Description, c.DiscountPercent, c.MaxUsageCount, c.UsedCount,
            c.ExpirationDate.AsUtc(), c.IsActive, c.IsValid, c.CreatedAt.AsUtc());

    public static SiteSettingsDto ToDto(this SiteSettings s, HttpRequest request) =>
        new(s.Id, s.SiteName, s.Slogan, request.ToAbsoluteUrl(s.LogoPath), s.ShippingFee,
            s.WelcomeDiscountEnabled, s.WelcomeDiscountPercent,
            s.ContactEmail, s.ContactPhone, s.Address, s.UpdatedAt.AsUtc(),
            s.FreeDeliveryEnabled, s.FreeDeliveryStartUtc.AsUtc(), s.FreeDeliveryEndUtc.AsUtc(), s.IsFreeDeliveryActiveNow, s.GoogleVerification);
}
