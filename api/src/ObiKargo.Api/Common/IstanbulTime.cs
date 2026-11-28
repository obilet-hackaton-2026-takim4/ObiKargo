namespace ObiKargo.Api.Common;

/// <summary>
/// Everything is stored and exchanged in UTC; "a day" in the product (search date, daily report) is a day in Turkey.
/// Turkey has been on UTC+3 all year since 2016, so a fixed offset is used instead of the tz database
/// (which is not guaranteed to exist in slim container images).
/// </summary>
public static class IstanbulTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(3);

    public static DateTime ToUtc(DateOnly day, TimeOnly localTime) =>
        DateTime.SpecifyKind(day.ToDateTime(localTime) - Offset, DateTimeKind.Utc);

    public static DateOnly LocalDate(DateTime utc) => DateOnly.FromDateTime(utc + Offset);

    /// <summary>UTC range [start, end) covering one local day.</summary>
    public static (DateTime StartUtc, DateTime EndUtc) DayRangeUtc(DateOnly day)
    {
        var start = ToUtc(day, TimeOnly.MinValue);
        return (start, start.AddDays(1));
    }
}
