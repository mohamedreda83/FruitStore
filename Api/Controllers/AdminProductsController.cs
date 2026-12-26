using FruitStore.Api.Dtos;
using FruitStore.Data;
using FruitStore.Interfaces;
using FruitStore.Models;
using FruitStore.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Api.Controllers;

[Route("api/admin/products")]
public class AdminProductsController : AdminApiControllerBase
{
    private readonly AppDbContext _context;
    private readonly IProductRepository _productRepo;
    private readonly ImageService _imageService;

    public AdminProductsController(AppDbContext context, IProductRepository productRepo, ImageService imageService)
    {
        _context = context;
        _productRepo = productRepo;
        _imageService = imageService;
    }

    /// <summary>All products (including hidden ones), newest first.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<ProductDto>>> List(
        [FromQuery] string? search, [FromQuery] string? category, [FromQuery] string? filter,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);

        // low = running out, hidden = not shown in the shop
        if (filter is "low" or "hidden")
        {
            var query = _context.Products.AsNoTracking().Include(p => p.Images)
                .Where(p => filter == "low" ? p.IsActive && p.StockQuantity <= 10 : !p.IsActive);
            if (!string.IsNullOrWhiteSpace(category)) query = query.Where(p => p.Category == category);
            if (!string.IsNullOrWhiteSpace(search)) query = query.Where(p => p.Name.Contains(search.Trim()));
            var count = await query.CountAsync();
            var rows = await query.OrderBy(p => p.StockQuantity).ThenBy(p => p.Id)
                .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
            return new PagedResult<ProductDto>(rows.Select(p => p.ToDto(Request)).ToList(), page, pageSize, count);
        }

        var items = await _productRepo.GetPagedAsync(page, pageSize, category, search, includeInactive: true);
        var total = await _productRepo.GetFilteredCountAsync(category, search, includeInactive: true);

        return new PagedResult<ProductDto>(items.Select(p => p.ToDto(Request)).ToList(), page, pageSize, total);
    }

    /// <summary>Distinct categories of active products (handy for a dropdown).</summary>
    [HttpGet("categories")]
    public async Task<ActionResult<IEnumerable<string>>> Categories()
        => Ok(await _productRepo.GetCategoriesAsync());

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProductDto>> Get(int id)
    {
        var product = await _productRepo.GetByIdAsync(id);
        if (product == null) return NotFound();
        return product.ToDto(Request);
    }

    /// <summary>Create a product. multipart/form-data (images are optional; the first one becomes primary).</summary>
    [HttpPost]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(ProductDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<ProductDto>> Create([FromForm] ProductFormRequest request)
    {
        var invalid = ValidateImageFiles(nameof(request.NewImages), request.NewImages);
        if (invalid != null) return invalid;

        var product = new Product
        {
            Name = request.Name.Trim(),
            Description = request.Description ?? string.Empty,
            Price = request.Price,
            StockQuantity = request.StockQuantity,
            Unit = string.IsNullOrWhiteSpace(request.Unit) ? "كجم" : request.Unit.Trim(),
            Category = request.Category?.Trim() ?? string.Empty,
            IsActive = request.IsActive,
            OfferPrice = request.OfferPrice,
            OfferStartDate = request.OfferStartDate.AsUtc(),
            OfferEndDate = request.OfferEndDate.AsUtc()
        };

        await _productRepo.CreateAsync(product);
        await AddImagesAsync(product.Id, request.NewImages);

        var created = await _productRepo.GetByIdAsync(product.Id);
        return CreatedAtAction(nameof(Get), new { id = product.Id }, created!.ToDto(Request));
    }

    /// <summary>
    /// Update a product (full update, same fields as create) and optionally delete / re-prioritise / add images.
    /// </summary>
    [HttpPut("{id:int}")]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<ProductDto>> Update(int id, [FromForm] ProductFormRequest request)
    {
        var product = await _productRepo.GetByIdAsync(id);
        if (product == null) return NotFound();

        var invalid = ValidateImageFiles(nameof(request.NewImages), request.NewImages);
        if (invalid != null) return invalid;

        if (request.PrimaryImageId is int primaryId &&
            (!product.Images.Any(i => i.Id == primaryId) || request.ImagesToDelete.Contains(primaryId)))
        {
            ModelState.AddModelError(nameof(request.PrimaryImageId), "الصورة الأساسية غير موجودة ضمن صور هذا المنتج.");
            return ValidationProblem(ModelState);
        }

        product.Name = request.Name.Trim();
        product.Description = request.Description ?? string.Empty;
        product.Price = request.Price;
        product.StockQuantity = request.StockQuantity;
        product.Unit = string.IsNullOrWhiteSpace(request.Unit) ? product.Unit : request.Unit.Trim();
        product.Category = request.Category?.Trim() ?? string.Empty;
        product.IsActive = request.IsActive;
        product.OfferPrice = request.OfferPrice;
        product.OfferStartDate = request.OfferStartDate.AsUtc();
        product.OfferEndDate = request.OfferEndDate.AsUtc();
        await _productRepo.UpdateAsync(product);

        // 1) delete requested images (DB first, then the files on disk)
        var toDelete = product.Images.Where(i => request.ImagesToDelete.Contains(i.Id)).ToList();
        if (toDelete.Count > 0)
        {
            _context.ProductImages.RemoveRange(toDelete);
            await _context.SaveChangesAsync();
            foreach (var img in toDelete) _imageService.DeleteImage(img.ImagePath);
        }

        // 2) change primary image
        if (request.PrimaryImageId is int newPrimary)
        {
            foreach (var img in product.Images) img.IsPrimary = img.Id == newPrimary;
            await _context.SaveChangesAsync();
        }

        // 3) add new images
        await AddImagesAsync(product.Id, request.NewImages);

        // 4) make sure a primary image always exists when the product has images
        var remaining = await _context.ProductImages
            .Where(i => i.ProductId == id).OrderBy(i => i.SortOrder).ThenBy(i => i.Id).ToListAsync();
        if (remaining.Count > 0 && !remaining.Any(i => i.IsPrimary))
        {
            remaining[0].IsPrimary = true;
            await _context.SaveChangesAsync();
        }

        var updated = await _productRepo.GetByIdAsync(id);
        return updated!.ToDto(Request);
    }

    /// <summary>Show / hide a product without sending the whole form (also used to "restore" a deleted one).</summary>
    [HttpPut("{id:int}/active")]
    public async Task<ActionResult<ProductDto>> SetActive(int id, [FromBody] SetActiveRequest request)
    {
        var product = await _productRepo.GetByIdAsync(id);
        if (product == null) return NotFound();

        product.IsActive = request.IsActive!.Value;
        await _productRepo.UpdateAsync(product);
        return product.ToDto(Request);
    }

    /// <summary>Same behaviour as the website: a soft delete (the product is hidden, order history stays intact).</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        if (!await _productRepo.ExistsAsync(id)) return NotFound();
        await _productRepo.DeleteAsync(id);
        return NoContent();
    }

    private async Task AddImagesAsync(int productId, IEnumerable<IFormFile> files)
    {
        var fileList = files.ToList();
        if (fileList.Count == 0) return;

        var hasPrimary = await _context.ProductImages.AnyAsync(i => i.ProductId == productId && i.IsPrimary);
        var nextOrder = (await _context.ProductImages
            .Where(i => i.ProductId == productId)
            .MaxAsync(i => (int?)i.SortOrder) ?? -1) + 1;

        foreach (var file in fileList)
        {
            var path = await _imageService.SaveImageAsync(file);
            if (path == null) continue;

            _context.ProductImages.Add(new ProductImage
            {
                ProductId = productId,
                ImagePath = path,
                IsPrimary = !hasPrimary,
                SortOrder = nextOrder++
            });
            hasPrimary = true;
        }
        await _context.SaveChangesAsync();
    }
}
