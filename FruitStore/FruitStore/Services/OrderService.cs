using FruitStore.Data;
using FruitStore.Interfaces;
using FruitStore.Models;
using FruitStore.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Services;

public class OrderService : IOrderService
{
    private readonly AppDbContext                 _context;
    private readonly ICartService                 _cartService;
    private readonly ICouponRepository            _couponRepo;
    private readonly ISiteSettingsRepository      _settingsRepo;
    private readonly UserManager<ApplicationUser> _userManager;

    public OrderService(
        AppDbContext context, ICartService cartService,
        ICouponRepository couponRepo, ISiteSettingsRepository settingsRepo,
        UserManager<ApplicationUser> userManager)
    {
        _context      = context;
        _cartService  = cartService;
        _couponRepo   = couponRepo;
        _settingsRepo = settingsRepo;
        _userManager  = userManager;
    }

    public async Task<(bool Success, string Message, Order? Order)> PlaceOrderAsync(
        CheckoutViewModel model, string? userId)
    {
        var cart = _cartService.GetCart();
        if (!cart.Items.Any())
            return (false, "سلة التسوق فارغة.", null);

        // Delivery type validation
        bool isPickup = model.DeliveryType == DeliveryType.Pickup;
        if (!isPickup)
        {
            if (string.IsNullOrWhiteSpace(model.Street))
                return (false, "العنوان التفصيلي مطلوب للتوصيل.", null);
            if (string.IsNullOrWhiteSpace(model.City))
                return (false, "المدينة مطلوبة للتوصيل.", null);
            if (string.IsNullOrWhiteSpace(model.Country))
                return (false, "الدولة مطلوبة للتوصيل.", null);
        }

        var settings = await _settingsRepo.GetAsync();

        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            // ── Stock validation & reduction ────────────────────────────
            var orderItems = new List<OrderItem>();
            decimal subtotal = 0;

            foreach (var ci in cart.Items)
            {
                var product = await _context.Products.FindAsync(ci.ProductId);
                if (product == null || !product.IsActive)
                    return (false, $"المنتج '{ci.ProductName}' لم يعد متاحاً.", null);

                if (product.StockQuantity < ci.Quantity)
                    return (false, $"الكمية المتاحة من '{product.Name}' هي {product.StockQuantity} فقط.", null);

                var reduced = await _context.Database.ExecuteSqlRawAsync(
                    "UPDATE Products SET StockQuantity = StockQuantity - {0} WHERE Id = {1} AND StockQuantity >= {0}",
                    ci.Quantity, product.Id);

                if (reduced == 0)
                    return (false, $"فشل حجز المنتج '{product.Name}'. يرجى المحاولة مجدداً.", null);

                decimal price     = product.HasActiveOffer ? product.OfferPrice!.Value : product.Price;
                decimal lineTotal = price * ci.Quantity;
                subtotal += lineTotal;

                orderItems.Add(new OrderItem
                {
                    ProductId     = product.Id,
                    ProductName   = product.Name,
                    UnitPrice     = price,
                    OriginalPrice = product.HasActiveOffer ? product.Price : null,
                    Quantity      = ci.Quantity,
                    LineTotal     = lineTotal
                });
            }

            // ── Coupon ───────────────────────────────────────────────────
            decimal couponDiscount        = 0;
            int?    couponId              = null;
            string? couponCode            = null;
            decimal?couponDiscountPercent = null;
            Coupon? coupon                = null;

            if (!string.IsNullOrEmpty(model.CouponCode))
            {
                if (string.IsNullOrEmpty(userId))
                    return (false, "يجب تسجيل الدخول لاستخدام كود الخصم.", null);

                var vr = await ValidateCouponAsync(model.CouponCode, userId);
                if (!vr.IsValid) return (false, vr.Message, null);

                coupon                = await _couponRepo.GetByCodeAsync(model.CouponCode);
                couponDiscount        = Math.Round(subtotal * coupon!.DiscountPercent / 100, 2);
                couponId              = coupon.Id;
                couponCode            = coupon.Code;
                couponDiscountPercent = coupon.DiscountPercent;
            }

            // ── Welcome discount ────────────────────────────────────────
            decimal          welcomeDiscount = 0;
            ApplicationUser? user            = null;
            if (!string.IsNullOrEmpty(userId))
            {
                user = await _userManager.FindByIdAsync(userId);
                if (user != null && !user.WelcomeDiscountUsed && settings.WelcomeDiscountEnabled)
                    welcomeDiscount = Math.Round(subtotal * settings.WelcomeDiscountPercent / 100, 2);
            }

            // ── Shipping fee: zero for pickup ───────────────────────────
            decimal shippingFee = isPickup ? 0m : settings.ShippingFee;

            decimal total = subtotal + shippingFee - couponDiscount - welcomeDiscount;
            if (total < 0) total = 0;

            // ── Build order ─────────────────────────────────────────────
            var order = new Order
            {
                UserId                = userId,
                GuestEmail            = string.IsNullOrEmpty(userId) ? model.Email    : null,
                GuestPhone            = string.IsNullOrEmpty(userId) ? model.Phone    : null,
                DeliveryType          = model.DeliveryType,
                ShippingFullName      = model.FullName,
                ShippingPhone         = model.Phone,
                ShippingStreet        = isPickup ? null : model.Street,
                ShippingCity          = isPickup ? null : model.City,
                ShippingState         = isPickup ? null : model.State,
                ShippingZipCode       = isPickup ? null : model.ZipCode,
                ShippingCountry       = isPickup ? null : model.Country,
                Subtotal              = subtotal,
                ShippingFee           = shippingFee,
                DiscountAmount        = couponDiscount,
                WelcomeDiscountAmount = welcomeDiscount,
                Total                 = total,
                CouponId              = couponId,
                CouponCode            = couponCode,
                CouponDiscountPercent = couponDiscountPercent,
                Notes                 = model.Notes,
                Status                = OrderStatus.Pending,
                Items                 = orderItems
            };

            _context.Orders.Add(order);
            await _context.SaveChangesAsync();

            // ── Coupon usage ────────────────────────────────────────────
            if (coupon != null && !string.IsNullOrEmpty(userId))
            {
                await _couponRepo.RecordUsageAsync(new CouponUsage
                    { CouponId = coupon.Id, UserId = userId, OrderId = order.Id });
                await _couponRepo.IncrementUsageCountAsync(coupon.Id);
            }

            // ── Welcome discount mark ───────────────────────────────────
            if (welcomeDiscount > 0 && user != null)
            {
                user.WelcomeDiscountUsed = true;
                await _userManager.UpdateAsync(user);
            }

            await transaction.CommitAsync();
            _cartService.ClearCart();
            return (true, "تم تقديم طلبك بنجاح!", order);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            return (false, $"حدث خطأ أثناء تقديم الطلب: {ex.Message}", null);
        }
    }

    public async Task<CouponValidationResult> ValidateCouponAsync(string code, string? userId)
    {
        if (string.IsNullOrWhiteSpace(code))
            return new() { IsValid = false, Message = "يرجى إدخال كود الخصم." };
        if (string.IsNullOrEmpty(userId))
            return new() { IsValid = false, Message = "يجب تسجيل الدخول لاستخدام كود الخصم." };

        var coupon = await _couponRepo.GetByCodeAsync(code);
        if (coupon == null)                                                 return new() { IsValid=false, Message="كود الخصم غير صحيح." };
        if (!coupon.IsActive)                                               return new() { IsValid=false, Message="هذا الكود غير مفعّل." };
        if (coupon.ExpirationDate.HasValue && coupon.ExpirationDate < DateTime.UtcNow)
                                                                            return new() { IsValid=false, Message="انتهت صلاحية هذا الكود." };
        if (coupon.UsedCount >= coupon.MaxUsageCount)                       return new() { IsValid=false, Message="تم استنفاد هذا الكود." };
        if (await _couponRepo.HasUserUsedCouponAsync(coupon.Id, userId))    return new() { IsValid=false, Message="لقد استخدمت هذا الكود من قبل." };

        return new()
        {
            IsValid         = true,
            Message         = $"✓ تم تطبيق خصم {coupon.DiscountPercent}%",
            DiscountPercent = coupon.DiscountPercent,
            CouponId        = coupon.Id
        };
    }
}
