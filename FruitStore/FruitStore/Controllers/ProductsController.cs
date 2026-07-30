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
        // IMPORTANT: EF Core DbContext is NOT thread-safe.
        // All repository calls must be awaited sequentially — never fire multiple
        // tasks concurrently against the same DbContext instance.

        var hasFilter = !string.IsNullOrEmpty(category) || !string.IsNullOrEmpty(search);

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

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddToCart(int productId, int quantity = 1)
    {
        var product = await _productRepo.GetByIdAsync(productId);
        if (product == null || !product.IsActive)
        {
            TempData["Error"] = "Product not found.";
            return RedirectToAction("Index");
        }

        if (quantity <= 0) quantity = 1;
        if (quantity > product.StockQuantity)
        {
            TempData["Error"] = $"Only {product.StockQuantity} items available.";
            return RedirectToAction("Details", new { id = productId });
        }

        var cartItem = new CartItem
        {
            ProductId = product.Id,
            ProductName = product.Name,
            UnitPrice = product.EffectivePrice,
            OriginalPrice = product.HasActiveOffer ? product.Price : null,
            Quantity = quantity,
            ImagePath = product.PrimaryImage,
            Unit = product.Unit
        };

        _cartService.AddToCart(cartItem);
        TempData["Success"] = $"{product.Name} added to cart!";
        return RedirectToAction("Index", "Cart");
    }
}
