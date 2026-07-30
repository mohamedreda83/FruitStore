using FruitStore.Models;

namespace FruitStore.Interfaces;

public interface ICartService
{
    Cart GetCart();
    void AddToCart(CartItem item);
    void UpdateQuantity(int productId, int quantity);
    void RemoveFromCart(int productId);
    void ClearCart();
    int GetCartCount();
}
