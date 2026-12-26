using FruitStore.Interfaces;
using FruitStore.Models;
using FruitStore.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace FruitStore.Controllers;

public class ProductsController : Controller
{
    private readonly IProductRepository _productRepo;
    private readonly ICartService _cartService;
    private const int PageSize = 12;

    public ProductsController(IProductRepository productRepo, ICartService cartService)
    {
        _productRepo = productRepo;
        _cartService = cartService;
    }

    public async Task<IActionResult> Index(string? category, string? search, int page = 1)
    {
        page = Math.Max(page, 1);

        // IMPORTANT: EF Core DbContext is NOT thread-safe.
        // All repository calls must be awaited sequentially — never fire multiple
        // tasks concurrently against the same DbContext instance.

        // Step 1: Get total count (supports filter-aware count)
        int totalCount = await _productRepo.GetFilteredCountAsync(category, search);

        // Step 2: Get current page of products
        var products = await _productRepo.GetPagedAsync(page, PageSize, category, search);

        // Step 3: Get category list
        var categories = await _productRepo.GetCategoriesAsync();

        var vm = new ProductListViewModel
        {
            Products = products,
            Categories = categories,
            SelectedCategory = category,
            Search = search,
            CurrentPage = page,
            TotalCount = totalCount,
            PageSize = PageSize,
            TotalPages = (int)Math.Ceiling(totalCount / (double)PageSize)
        };

        return View(vm);
    }

    public async Task<IActionResult> Details(int id)
    {
        var product = await _productRepo.GetByIdAsync(id);
        if (product == null || !product.IsActive) return NotFound();
        return View(product);
    }

    /// <summary>
    /// Adds a product to the cart. The person can specify EITHER a quantity/weight
    /// (e.g. 1.5 kg) OR a money amount they want to spend (e.g. 100 EGP) — whichever
    /// is provided, the other is derived automatically from the product's unit price.
    /// If both are supplied, "amount" takes priority since it was the most recently edited field.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddToCart(int productId, decimal? quantity = null, decimal? amount = null)
    {
        var product = await _productRepo.GetByIdAsync(productId);
        if (product == null || !product.IsActive)
        {
            TempData["Error"] = "المنتج غير موجود.";
            return RedirectToAction("Index");
        }

        decimal unitPrice = product.EffectivePrice;
        decimal finalQuantity;
        decimal? fixedAmount = null;

        if (amount.HasValue && amount.Value > 0)
        {
            // Money entered → this exact amount is what gets charged, full stop.
            // Quantity is only derived for display/stock-checking purposes and is
            // never used to recompute the price back — that's what caused amounts
            // like "100" to silently become "99.99" after a rounded quantity.
            fixedAmount = Math.Round(amount.Value, 2);
            finalQuantity = unitPrice > 0 ? Math.Round(fixedAmount.Value / unitPrice, 3) : 0;
        }
        else if (quantity.HasValue && quantity.Value > 0)
        {
            finalQuantity = Math.Round(quantity.Value, 3);
        }
        else
        {
            // Nothing sent means "one"; an explicit zero or negative value is an error.
            finalQuantity = quantity.HasValue || amount.HasValue ? 0 : 1;
        }

        if (finalQuantity <= 0)
        {
            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                return BadRequest(new { message = "الكمية غير صحيحة." });
            TempData["Error"] = "الكمية غير صحيحة.";
            return RedirectToAction("Details", new { id = productId });
        }

        var inCart = _cartService.GetCart().Items.FirstOrDefault(i => i.ProductId == productId)?.Quantity ?? 0;
        if (finalQuantity + inCart > product.StockQuantity)
        {
            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                return BadRequest(new { message = $"المتاح من '{product.Name}' هو {product.StockQuantity:0.###} {product.Unit} فقط." });
            TempData["Error"] = $"الكمية المتاحة من '{product.Name}' هي {product.StockQuantity:0.###} {product.Unit} فقط.";
            return RedirectToAction("Details", new { id = productId });
        }

        var cartItem = new CartItem
        {
            ProductId = product.Id,
            ProductName = product.Name,
            UnitPrice = unitPrice,
            OriginalPrice = product.HasActiveOffer ? product.Price : null,
            Quantity = finalQuantity,
            FixedAmount = fixedAmount,
            ImagePath = product.PrimaryImage,
            Unit = product.Unit
        };

        _cartService.AddToCart(cartItem);
        // The grid adds with fetch and shows its own feedback.
        if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            return Json(new { count = _cartService.GetCartCount() });
        TempData["Success"] = $"تمت إضافة {product.Name} إلى السلة.";
        return RedirectToAction("Index", "Cart");
    }
}
