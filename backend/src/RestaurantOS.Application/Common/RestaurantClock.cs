namespace RestaurantOS.Application.Common;

// The database stores UTC. "Today" for the restaurant means today in Berlin,
// so order numbers and daily stats roll over at local midnight, not at 00:00 UTC.
public static class RestaurantClock
{
    private static readonly TimeZoneInfo BerlinTimeZone = FindTimeZone();

    public static DateTime Today(TimeProvider timeProvider) =>
        TimeZoneInfo.ConvertTimeFromUtc(timeProvider.GetUtcNow().UtcDateTime, BerlinTimeZone).Date;

    public static DateTime ToLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), BerlinTimeZone);

    public static DateTime ToUtc(DateTime local) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), BerlinTimeZone);

    // Local midnight of the given day, converted to UTC for database queries.
    public static DateTime StartOfDayUtc(DateTime localDate) => ToUtc(localDate.Date);

    private static TimeZoneInfo FindTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("W. Europe Standard Time");
        }
    }
}
