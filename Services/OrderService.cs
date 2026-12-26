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
    private readonly IAdminNotificationService     _notifier;
    private readonly ILogger<OrderService>        _logger;
    private readonly StoreMailer                  _mailer;
    private readonly IntegrationSettingsService   _integration;
    private readonly GameService                  _game;

    public OrderService(
        AppDbContext context, ICartService cartService,
        ICouponRepository couponRepo, ISiteSettingsRepository settingsRepo,
        UserManager<ApplicationUser> userManager, IAdminNotificationService notifier,
        ILogger<OrderService> logger, StoreMailer mailer, IntegrationSettingsService integration, GameService game)
    {
        _context      = context;
        _cartService  = cartService;
        _couponRepo   = couponRepo;
        _settingsRepo = settingsRepo;
        _userManager  = userManager;
        _notifier     = notifier;
        _logger       = logger;
        _mailer       = mailer;
        _integration  = integration;
        _game         = game;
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

        if (model.PaymentMethod == PaymentMethod.Wallet && await _integration.GetWalletAsync() == null)
            return (false, "الدفع بالتحويل مش متاح دلوقتي. اختار الدفع عند الاستلام.", null);

        var settings = await _settingsRepo.GetAsync();

        // ── EF Core + SqlServerRetryingExecutionStrategy compatibility ──────
        // The DbContext is configured with EnableRetryOnFailure (Program.cs),
        // which installs a retrying execution strategy. That strategy must own
        // and retry the ENTIRE unit of work — including opening/committing the
        // transaction itself — as a single retriable block. Calling
        // _context.Database.BeginTransactionAsync() directly (as this used to
        // do) throws:
        //   "The configured execution strategy 'SqlServerRetryingExecutionStrategy'
        //    does not support user-initiated transactions."
        // The fix is exactly what EF Core docs prescribe: obtain the strategy via
        // DbContext.Database.CreateExecutionStrategy() and run every operation
        // that must be atomic (order + order items + stock updates + coupon
        // usage + welcome-discount flag) inside strategy.ExecuteAsync, with the
        // transaction created and committed from inside that same delegate so a
        // transient failure retries the whole thing together, never partially.
        var strategy = _context.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            // A retry must start clean instead of re-saving entities from the failed attempt.
            _context.ChangeTracker.Clear();
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // ── Stock validation & reduction ────────────────────────────
                var orderItems = new List<OrderItem>();
                decimal subtotal = 0;

                // Fixed order, so two carts with the same products can't deadlock.
                foreach (var ci in cart.Items.OrderBy(i => i.ProductId))
                {
                    var product = await _context.Products.FindAsync(ci.ProductId);
                    if (product == null || !product.IsActive)
                    {
                        await transaction.RollbackAsync();
                        return (false, $"المنتج '{ci.ProductName}' لم يعد متاحاً.", (Order?)null);
                    }

                    decimal price = product.EffectivePrice;
                    // A "spend this amount" line keeps its amount; what it buys follows the
                    // price right now, not the price when it was put in the cart.
                    decimal quantity = ci.FixedAmount.HasValue && price > 0
                        ? Math.Round(ci.FixedAmount.Value / price, 3)
                        : ci.Quantity;
                    if (quantity <= 0)
                    {
                        await transaction.RollbackAsync();
                        return (false, $"كمية المنتج '{product.Name}' غير صحيحة.", (Order?)null);
                    }

                    if (product.StockQuantity < quantity)
                    {
                        await transaction.RollbackAsync();
                        return (false, $"الكمية المتاحة من '{product.Name}' هي {product.StockQuantity} {product.Unit} فقط.", (Order?)null);
                    }

                    var reduced = await _context.Database.ExecuteSqlRawAsync(
                        "UPDATE Products SET StockQuantity = StockQuantity - {0} WHERE Id = {1} AND StockQuantity >= {0}",
                        quantity, product.Id);

                    if (reduced == 0)
                    {
                        await transaction.RollbackAsync();
                        return (false, $"فشل حجز المنتج '{product.Name}'. يرجى المحاولة مجدداً.", (Order?)null);
                    }

                    // Respect the exact amount the person typed when they added this item by
                    // money rather than weight — never recompute it from quantity × price,
                    // since that silently drifts the charged total (e.g. 100 EGP → 99.99 EGP)
                    // due to the quantity having been rounded to 3 decimal places.
                    decimal lineTotal = ci.FixedAmount ?? Math.Round(price * quantity, 2);
                    subtotal += lineTotal;

                    orderItems.Add(new OrderItem
                    {
                        ProductId     = product.Id,
                        ProductName   = product.Name,
                        UnitPrice     = price,
                        OriginalPrice = product.HasActiveOffer ? product.Price : null,
                        Quantity      = quantity,
                        LineTotal     = lineTotal
                    });
                }

                // ── Coupon: waives the delivery fee only (never discounts products) ──
                int?    couponId   = null;
                string? couponCode = null;
                Coupon? coupon     = null;
                bool    couponWaivesShipping = false;

                if (!string.IsNullOrEmpty(model.CouponCode))
                {
                    if (string.IsNullOrEmpty(userId))
                    {
                        await transaction.RollbackAsync();
                        return (false, "يجب تسجيل الدخول لاستخدام كود الخصم.", (Order?)null);
                    }

                    var vr = await ValidateCouponAsync(model.CouponCode, userId);
                    if (!vr.IsValid)
                    {
                        await transaction.RollbackAsync();
                        return (false, vr.Message, (Order?)null);
                    }

                    coupon               = await _couponRepo.GetByCodeAsync(model.CouponCode);
                    couponId             = coupon!.Id;
                    couponCode           = coupon.Code;
                    couponWaivesShipping = true;
                }

                // ── Welcome discount (still a product-subtotal discount) ─────
                decimal          welcomeDiscount = 0;
                ApplicationUser? user            = null;
                if (!string.IsNullOrEmpty(userId))
                {
                    user = await _userManager.FindByIdAsync(userId);
                    if (user != null && !user.WelcomeDiscountUsed && settings.WelcomeDiscountEnabled)
                        welcomeDiscount = Math.Round(subtotal * settings.WelcomeDiscountPercent / 100, 2);
                }

                // ── Shipping fee: original price is what's configured in settings.
                // It can be waived (down to 0) by: pickup, an applied coupon, or an
                // active site-wide free-delivery promo window — in that priority order,
                // since pickup simply has no delivery to begin with.
                decimal originalShippingFee = settings.ShippingFee;
                decimal shippingFee;
                decimal shippingDiscount = 0;
                string? freeDeliverySource = null;
                int?    gameWinnerId = null;

                if (isPickup)
                {
                    shippingFee = 0m;
                }
                else if (couponWaivesShipping)
                {
                    shippingFee        = 0m;
                    shippingDiscount   = originalShippingFee;
                    freeDeliverySource = "Coupon";
                }
                else if (settings.IsFreeDeliveryActiveNow)
                {
                    shippingFee        = 0m;
                    shippingDiscount   = originalShippingFee;
                    freeDeliverySource = "Promo";
                }
                else if (originalShippingFee > 0 && await _game.TryUsePrizeAsync(userId) is { } prize)
                {
                    shippingFee        = 0m;
                    shippingDiscount   = originalShippingFee;
                    freeDeliverySource = "Game";
                    gameWinnerId       = prize;
                }
                else
                {
                    shippingFee = originalShippingFee;
                }

                decimal total = subtotal + shippingFee - welcomeDiscount;
                if (total < 0) total = 0;

                bool byWallet = model.PaymentMethod == PaymentMethod.Wallet && total > 0;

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
                    ShippingLatitude      = isPickup ? null : model.Latitude,
                    ShippingLongitude     = isPickup ? null : model.Longitude,
                    Subtotal              = subtotal,
                    ShippingFee           = isPickup ? 0m : originalShippingFee, // original price, for the crossed-out display
                    DiscountAmount        = shippingDiscount,                    // amount taken off delivery
                    WelcomeDiscountAmount = welcomeDiscount,
                    Total                 = total,
                    CouponId              = couponId,
                    CouponCode            = couponCode,
                    FreeDeliverySource    = freeDeliverySource,
                    GameWinnerId          = gameWinnerId,
                    Notes                 = model.Notes,
                    Status                = OrderStatus.Pending,
                    PaymentMethod         = byWallet ? PaymentMethod.Wallet : PaymentMethod.Cash,
                    PaymentStatus         = byWallet ? PaymentStatus.AwaitingTransfer : PaymentStatus.None,
                    Items                 = orderItems
                };

                _context.Orders.Add(order);
                await _context.SaveChangesAsync();

                // ── Coupon usage ────────────────────────────────────────────
                if (coupon != null && !string.IsNullOrEmpty(userId))
                {
                    await _couponRepo.RecordUsageAsync(new CouponUsage
                        { CouponId = coupon.Id, UserId = userId, OrderId = order.Id });
                    if (!await _couponRepo.TryIncrementUsageCountAsync(coupon.Id))
                    {
                        await transaction.RollbackAsync();
                        _context.ChangeTracker.Clear();
                        return (false, "تم استنفاد هذا الكود.", (Order?)null);
                    }
                }

                // ── Welcome discount mark ───────────────────────────────────
                if (welcomeDiscount > 0 && user != null)
                {
                    user.WelcomeDiscountUsed = true;
                    await _userManager.UpdateAsync(user);
                }

                await transaction.CommitAsync();
                _cartService.ClearCart();

                // New order from a customer — tell every connected admin right away.
                var customerLabel = user != null
                    ? $"{user.FirstName} {user.LastName}".Trim()
                    : (string.IsNullOrEmpty(model.FullName) ? "عميل جديد" : model.FullName);
                await _notifier.NotifyAsync(
                    AdminNotificationType.NewOrder,
                    "طلب جديد",
                    $"طلب جديد #{order.Id} من {customerLabel} بقيمة {order.Total:#,##0.##} ج.م" + (byWallet ? "، هيدفع بالتحويل" : ""),
                    $"/Admin/OrderDetails/{order.Id}");
                await _mailer.OrderPlacedAsync(order.Id);

                return (true, "تم تقديم طلبك بنجاح!", (Order?)order);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                // Otherwise saving the notification below would also save the failed order.
                _context.ChangeTracker.Clear();
                _logger.LogError(ex, "Placing an order failed");

                // A problem on the customer's side while placing an order —
                // the admin should know even though the customer just sees a
                // friendly retry message.
                await _notifier.NotifyAsync(
                    AdminNotificationType.OrderFailed,
                    "فشل في تقديم طلب",
                    "تعذّر إتمام طلب من جهة المستخدم. راجع سجل الخادم للتفاصيل.");

                return (false, "حدث خطأ أثناء تقديم الطلب. حاول مرة أخرى.", (Order?)null);
            }
        });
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
            Message         = "✓ تم تطبيق الكوبون — رسوم التوصيل مجاناً!",
            DiscountPercent = 0, // coupons no longer discount a percentage of the order
            CouponId        = coupon.Id
        };
    }
}
