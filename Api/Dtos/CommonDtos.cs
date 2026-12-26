namespace FruitStore.Api.Dtos;

public record PagedResult<T>(List<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public class SetActiveRequest
{
    [System.ComponentModel.DataAnnotations.Required]
    public bool? IsActive { get; set; }
}
