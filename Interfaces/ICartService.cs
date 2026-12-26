using FruitStore.Models;

namespace FruitStore.Interfaces;

public interface ICartService
{
    Cart GetCart();
    void AddToCart(CartItem item);
    Task<string?> UpdateQuantityAsync(int productId, decimal quantity);

    /// <summary>
    /// Updates a line's price directly from the Cart, using the same "amount to
    /// spend" business logic already used on the Product Details page (حسب
    /// المبلغ): the person enters the exact amount (LineTotal) they want that
    /// line to cost. The per-unit price always comes from the live product
    /// record (never from client input), and Quantity is re-derived from
    /// amount ÷ unit price — so the relationship between price, quantity and
    /// line total stays exactly the one already enforced when adding to cart.
    /// Returns a result describing success/failure so the controller can show
    /// a clear validation message instead of silently doing nothing.
    /// </summary>
    Task<CartPriceUpdateResult> UpdateLinePriceAsync(int productId, decimal newAmount);

    void RemoveFromCart(int productId);
    void ClearCart();
    int GetCartCount();
}

public class CartPriceUpdateResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public CartItem? UpdatedItem { get; set; }
    public decimal Subtotal { get; set; }
}
