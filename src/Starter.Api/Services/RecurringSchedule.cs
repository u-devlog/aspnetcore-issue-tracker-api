using Starter.Api.Enums;

namespace Starter.Api.Services;

public sealed class RecurringClock(IConfiguration configuration)
{
    private readonly TimeZoneInfo zone = TimeZoneInfo.FindSystemTimeZoneById(
        configuration["RecurringTasks:TimeZone"] ?? "Asia/Seoul");
    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone));
}

public static class RecurringSchedule
{
    public static DateOnly? FirstOnOrAfter(DateOnly anchor, RecurrenceFrequency frequency, DateOnly date)
    {
        if (date <= anchor) return anchor;
        try
        {
            if (frequency == RecurrenceFrequency.DAILY) return date;
            if (frequency == RecurrenceFrequency.WEEKLY)
                return anchor.AddDays(((date.DayNumber - anchor.DayNumber + 6) / 7) * 7);

            var candidate = new DateOnly(date.Year, date.Month, Math.Min(anchor.Day, DateTime.DaysInMonth(date.Year, date.Month)));
            if (candidate >= date) return candidate;
            var following = new DateOnly(date.Year, date.Month, 1).AddMonths(1);
            return new DateOnly(following.Year, following.Month, Math.Min(anchor.Day, DateTime.DaysInMonth(following.Year, following.Month)));
        }
        catch (ArgumentOutOfRangeException) { return null; }
    }

    public static DateOnly? After(DateOnly anchor, RecurrenceFrequency frequency, DateOnly occurrence) =>
        occurrence == DateOnly.MaxValue ? null : FirstOnOrAfter(anchor, frequency, occurrence.AddDays(1));
}
