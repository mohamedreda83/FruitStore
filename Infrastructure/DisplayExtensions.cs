using System.Globalization;

namespace FruitStore.Infrastructure;

/// <summary>
/// The database stores UTC. The hosting server's own time zone is irrelevant to an Egyptian
/// shop, so every conversion shown to (or typed by) a person goes through Cairo time.
/// </summary>
public static class DisplayExtensions
{
    private static readonly TimeZoneInfo Cairo = FindCairo();

    private static TimeZoneInfo FindCairo()
    {
        foreach (var id in new[] { "Egypt Standard Time", "Africa/Cairo" })
            if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var tz)) return tz;
        return TimeZoneInfo.CreateCustomTimeZone("Cairo", TimeSpan.FromHours(2), "Cairo", "Cairo");
    }

    /// <summary>UTC (from the database) → Cairo wall-clock time.</summary>
    public static DateTime ToCairo(this DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Cairo);

    /// <summary>Cairo wall-clock time (from a datetime-local input) → UTC.</summary>
    public static DateTime FromCairo(this DateTime local)
    {
        var value = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        // The hour skipped when summer time starts does not exist; move past it.
        if (Cairo.IsInvalidTime(value)) value = value.AddHours(1);
        return TimeZoneInfo.ConvertTimeToUtc(value, Cairo);
    }

    /// <summary>Money without hiding piasters: 100 → "100", 99.5 → "99.5".</summary>
    public static string Money(this decimal value) =>
        value.ToString("#,##0.##", CultureInfo.InvariantCulture);
}
