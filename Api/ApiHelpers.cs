namespace FruitStore.Api;

public static class ApiHelpers
{
    /// <summary>"/images/products/x.jpg" → "https://host/images/products/x.jpg" so the app can load it directly.</summary>
    public static string? ToAbsoluteUrl(this HttpRequest request, string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        if (path.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return path;
        return $"{request.Scheme}://{request.Host}{(path.StartsWith('/') ? string.Empty : "/")}{path}";
    }

    /// <summary>
    /// The database stores UTC but EF hands back Kind=Unspecified, which serializes WITHOUT a "Z"
    /// (Dart's DateTime.parse would then treat it as local time). Marking it UTC fixes that.
    /// Incoming Unspecified values are also treated as UTC.
    /// </summary>
    public static DateTime AsUtc(this DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    public static DateTime? AsUtc(this DateTime? value) => value.HasValue ? value.Value.AsUtc() : null;
}

public static class Paging
{
    public static (int Page, int PageSize) Normalize(int page, int pageSize, int maxPageSize = 100)
        => (Math.Max(page, 1), Math.Clamp(pageSize, 1, maxPageSize));
}
