using PersonalOS.Application.Abstractions.Services;

namespace PersonalOS.Infrastructure.Services;

public sealed class SystemDateTimeProvider : IDateTimeProvider
{
    public DateTime UtcNow => DateTime.UtcNow;
    public DateTime LocalNow => DateTime.Now;
    public DateOnly LocalToday => DateOnly.FromDateTime(DateTime.Now);

    public DateTime ToLocal(DateTime utcDateTime)
    {
        var utc = utcDateTime.Kind == DateTimeKind.Utc
            ? utcDateTime
            : DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);
        return utc.ToLocalTime();
    }

    public DateTime ToUtc(DateTime localDateTime)
    {
        if (localDateTime.Kind == DateTimeKind.Utc) return localDateTime;
        var local = localDateTime.Kind == DateTimeKind.Local
            ? localDateTime
            : DateTime.SpecifyKind(localDateTime, DateTimeKind.Local);
        return local.ToUniversalTime();
    }

    public (DateTime StartUtc, DateTime EndUtc) GetLocalDayRangeUtc(DateOnly localDate)
    {
        var startLocal = localDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local);
        var endLocal = localDate.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Local);
        return (startLocal.ToUniversalTime(), endLocal.ToUniversalTime());
    }

    public (DateTime StartUtc, DateTime EndUtc) GetLocalMonthRangeUtc(int year, int month)
    {
        var startDate = new DateOnly(year, month, 1);
        var endDate = startDate.AddMonths(1);
        var startLocal = startDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local);
        var endLocal = endDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local);
        return (startLocal.ToUniversalTime(), endLocal.ToUniversalTime());
    }
}
