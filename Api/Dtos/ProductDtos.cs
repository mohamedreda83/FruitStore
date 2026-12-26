using System.ComponentModel.DataAnnotations;

namespace FruitStore.Api.Dtos;

public record ProductImageDto(int Id, string Path, string Url, bool IsPrimary, int SortOrder);

public record ProductDto(
    int Id,
    string Name,
    string Description,
    decimal Price,
    decimal StockQuantity,
    string Unit,
    string Category,
    bool IsActive,
    decimal? OfferPrice,
    DateTime? OfferStartDate,
    DateTime? OfferEndDate,
    bool HasActiveOffer,
    decimal EffectivePrice,
    string? PrimaryImageUrl,
    List<ProductImageDto> Images,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

/// <summary>multipart/form-data body used by both create (POST) and update (PUT).</summary>
public class ProductFormRequest : IValidatableObject
{
    [Required(ErrorMessage = "اسم المنتج مطلوب"), MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string? Description { get; set; }

    [Range(0.01, 9999999, ErrorMessage = "السعر يجب أن يكون أكبر من صفر")]
    public decimal Price { get; set; }

    [Range(0, 9999999, ErrorMessage = "الكمية يجب أن تكون صفراً أو أكثر")]
    public decimal StockQuantity { get; set; }

    [MaxLength(100)]
    public string? Unit { get; set; }

    [MaxLength(100)]
    public string? Category { get; set; }

    public bool IsActive { get; set; } = true;

    [Range(0.01, 9999999, ErrorMessage = "سعر العرض يجب أن يكون أكبر من صفر")]
    public decimal? OfferPrice { get; set; }

    /// <summary>ISO-8601, preferably UTC (e.g. 2026-10-25T00:00:00Z).</summary>
    public DateTime? OfferStartDate { get; set; }
    public DateTime? OfferEndDate { get; set; }

    /// <summary>New image files to upload (jpg / jpeg / png / webp, max 5 MB each, max 10 per request).</summary>
    public List<IFormFile> NewImages { get; set; } = new();

    /// <summary>Update only: ids of existing images to delete (repeat the key once per id).</summary>
    public List<int> ImagesToDelete { get; set; } = new();

    /// <summary>Update only: id of the existing image that should become the primary one.</summary>
    public int? PrimaryImageId { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (OfferPrice.HasValue && OfferPrice.Value >= Price)
            yield return new ValidationResult("سعر العرض يجب أن يكون أقل من السعر الأصلي", new[] { nameof(OfferPrice) });

        // Without both dates the price would be saved but the offer would never start.
        if (OfferPrice.HasValue && (!OfferStartDate.HasValue || !OfferEndDate.HasValue))
            yield return new ValidationResult("حدّد بداية ونهاية العرض", new[] { nameof(OfferStartDate) });
        if (OfferStartDate.HasValue && OfferEndDate.HasValue && OfferEndDate.Value < OfferStartDate.Value)
            yield return new ValidationResult("تاريخ انتهاء العرض يجب أن يكون بعد تاريخ البدء", new[] { nameof(OfferEndDate) });
    }
}
