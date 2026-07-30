using FruitStore.Interfaces;
using FruitStore.Models;
using Microsoft.AspNetCore.Mvc;

namespace FruitStore.Controllers;

public class HomeController : Controller
{
    private readonly IProductRepository _productRepo;

    public HomeController(IProductRepository productRepo)
    {
        _productRepo = productRepo;
    }

    public async Task<IActionResult> Index()
    {
        var products = await _productRepo.GetAllAsync();
        var featured = products.Where(p => p.HasActiveOffer || p.StockQuantity > 0)
                               .Take(8)
                               .ToList();
        return View(featured);
    }

    public IActionResult Privacy() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View();
}
