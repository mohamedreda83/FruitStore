using FruitStore.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace FruitStore.Controllers;

public class CartController : Controller
{
    private readonly ICartService _cartService;

    public CartController(ICartService cartService) { _cartService = cartService; }

    public IActionResult Index()
    {
        var cart = _cartService.GetCart();
        return View(cart);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateQuantity(int productId, decimal quantity)
    {
        var error = await _cartService.UpdateQuantityAsync(productId, quantity);
        if (error != null) TempData["Error"] = error;
        return RedirectToAction("Index");
    }

    /// <summary>
    /// Lets the person edit a line's price directly from the Cart (previously
    /// only possible from the Product Details page's "حسب المبلغ" entry mode).
    /// Recomputes quantity/line total/cart subtotal & total server-side using
    /// the same business logic AddToCart already uses — the client never
    /// supplies a unit price. Supports both a normal form post (redirects back
    /// to Cart) and an AJAX call (returns JSON so the page can update totals
    /// in place without a full reload).
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdatePrice(int productId, decimal amount)
    {
        var result = await _cartService.UpdateLinePriceAsync(productId, amount);

        bool isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";
        if (isAjax)
        {
            return Json(new
            {
                success  = result.Success,
                message  = result.Message,
                quantity = result.UpdatedItem?.Quantity,
                unit     = result.UpdatedItem?.Unit,
                lineTotal = result.UpdatedItem?.LineTotal,
                subtotal = result.Subtotal
            });
        }

        if (!result.Success) TempData["Error"] = result.Message;
        return RedirectToAction("Index");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Remove(int productId)
    {
        _cartService.RemoveFromCart(productId);
        TempData["Success"] = "تم حذف المنتج من السلة.";
        return RedirectToAction("Index");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Clear()
    {
        _cartService.ClearCart();
        return RedirectToAction("Index");
    }

    public IActionResult Count()
    {
        return Json(_cartService.GetCartCount());
    }
}
