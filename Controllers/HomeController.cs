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
        ViewBag.Categories = products.Where(p => !string.IsNullOrWhiteSpace(p.Category))
                                     .GroupBy(p => p.Category)
                                     .Select(g => (Name: g.Key, Image: g.Select(p => p.PrimaryImage).FirstOrDefault(i => i != null)))
                                     .ToList();
        return View(featured);
    }
}
