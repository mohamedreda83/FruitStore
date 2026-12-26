using System.Text.Json;
using FruitStore.Interfaces;
using FruitStore.Models;

namespace FruitStore.Services;

public class CartService : ICartService
{
    private const string CartSessionKey = "Cart";
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IProductRepository _productRepo;

    public CartService(IHttpContextAccessor httpContextAccessor, IProductRepository productRepo)
    {
        _httpContextAccessor = httpContextAccessor;
        _productRepo = productRepo;
    }

    private ISession Session => _httpContextAccessor.HttpContext!.Session;

    public Cart GetCart()
    {
        var json = Session.GetString(CartSessionKey);
        if (string.IsNullOrEmpty(json)) return new Cart();
        return JsonSerializer.Deserialize<Cart>(json) ?? new Cart();
    }

    private void SaveCart(Cart cart)
    {
        Session.SetString(CartSessionKey, JsonSerializer.Serialize(cart));
    }

    public void AddToCart(CartItem item)
    {
        var cart = GetCart();
        var existing = cart.Items.FirstOrDefault(i => i.ProductId == item.ProductId);
        if (existing != null)
        {
            existing.Quantity = Math.Round(existing.Quantity + item.Quantity, 3);
            existing.UnitPrice = item.UnitPrice; // refresh price

            // Combine fixed amounts exactly (no re-derivation from quantity) when either
            // the existing line or the new addition was entered as a money amount.
            if (existing.FixedAmount.HasValue || item.FixedAmount.HasValue)
                existing.FixedAmount = Math.Round((existing.FixedAmount ?? existing.UnitPrice * (existing.Quantity - item.Quantity))
                                                    + (item.FixedAmount ?? item.UnitPrice * item.Quantity), 2);

            existing.OriginalPrice = item.OriginalPrice;
        }
        else
        {
            cart.Items.Add(item);
        }
        SaveCart(cart);
    }

    /// <summary>Returns a message for the customer when the quantity had to be limited, else null.</summary>
    public async Task<string?> UpdateQuantityAsync(int productId, decimal quantity)
    {
        var cart = GetCart();
        var item = cart.Items.FirstOrDefault(i => i.ProductId == productId);
        if (item == null) return null;

        string? message = null;
        var product = await _productRepo.GetByIdAsync(productId, includeImages: false);
        if (quantity <= 0 || product == null || !product.IsActive || product.StockQuantity <= 0)
        {
            cart.Items.Remove(item);
            if (quantity > 0) message = $"المنتج '{item.ProductName}' لم يعد متاحاً وتم حذفه من السلة.";
        }
        else
        {
            if (quantity > product.StockQuantity)
            {
                quantity = product.StockQuantity;
                message = $"الكمية المتاحة من '{product.Name}' هي {product.StockQuantity:0.###} {product.Unit} فقط.";
            }
            item.Quantity = Math.Round(quantity, 3);
            item.UnitPrice = product.EffectivePrice;
            item.OriginalPrice = product.HasActiveOffer ? product.Price : null;
            // Changing the quantity by hand ends "spend this exact amount" mode.
            item.FixedAmount = null;
        }
        SaveCart(cart);
        return message;
    }

    public async Task<CartPriceUpdateResult> UpdateLinePriceAsync(int productId, decimal newAmount)
    {
        var cart = GetCart();
        var item = cart.Items.FirstOrDefault(i => i.ProductId == productId);
        if (item == null)
            return new CartPriceUpdateResult { Success = false, Message = "المنتج غير موجود في السلة." };

        // Validation: not negative, not invalid, and (like every other cart/checkout
        // money value in this project) rounded to 2 decimal places.
        if (newAmount <= 0)
            return new CartPriceUpdateResult { Success = false, Message = "السعر يجب أن يكون أكبر من صفر." };

        // The per-unit price is never taken from client input — always re-read the
        // live product record, exactly like AddToCart does, so a person can't set an
        // arbitrary unit price for a line by tampering with the request.
        var product = await _productRepo.GetByIdAsync(productId, includeImages: false);
        if (product == null || !product.IsActive)
            return new CartPriceUpdateResult { Success = false, Message = "هذا المنتج لم يعد متاحاً." };

        decimal unitPrice = product.EffectivePrice;
        if (unitPrice <= 0)
            return new CartPriceUpdateResult { Success = false, Message = "تعذّر تحديد سعر هذا المنتج." };

        decimal roundedAmount = Math.Round(newAmount, 2);

        // Same "أدخل المبلغ" business rule used on Product Details: the amount is
        // fixed/authoritative, and quantity is only ever derived from it for
        // display/stock purposes — never the other way around.
        decimal derivedQuantity = Math.Round(roundedAmount / unitPrice, 3);

        if (derivedQuantity <= 0)
            return new CartPriceUpdateResult { Success = false, Message = "المبلغ المدخل صغير جداً." };

        if (derivedQuantity > product.StockQuantity)
            return new CartPriceUpdateResult
            {
                Success = false,
                Message = $"الكمية المتاحة من '{product.Name}' هي {product.StockQuantity} {product.Unit} فقط " +
                           $"(بحد أقصى {Math.Round(product.StockQuantity * unitPrice, 2)} ج)."
            };

        item.UnitPrice     = unitPrice;
        item.OriginalPrice = product.HasActiveOffer ? product.Price : null;
        item.Quantity      = derivedQuantity;
        item.FixedAmount   = roundedAmount;

        SaveCart(cart);

        return new CartPriceUpdateResult
        {
            Success     = true,
            Message     = "تم تحديث السعر بنجاح.",
            UpdatedItem = item,
            Subtotal    = cart.Subtotal
        };
    }

    public void RemoveFromCart(int productId)
    {
        var cart = GetCart();
        cart.Items.RemoveAll(i => i.ProductId == productId);
        SaveCart(cart);
    }

    public void ClearCart()
    {
        Session.Remove(CartSessionKey);
    }

    public int GetCartCount()
    {
        // Number of distinct line items in the cart (badge shows item count, not fractional weight)
        return GetCart().Items.Count;
    }
}
