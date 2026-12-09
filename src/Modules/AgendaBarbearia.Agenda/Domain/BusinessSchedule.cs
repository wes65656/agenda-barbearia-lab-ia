namespace AgendaBarbearia.Agenda;

public sealed class BusinessSchedule(TimeProvider timeProvider)
{
    public const string TimeZoneId = "America/Maceio";
    private static readonly TimeZoneInfo BusinessTimeZone = TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);

    public DateTimeOffset ToUtc(DateTime localTime)
    {
        if (localTime.Kind != DateTimeKind.Unspecified)
        {
            throw new ArgumentException("Informe horário local sem offset.", nameof(localTime));
        }

        if (BusinessTimeZone.IsInvalidTime(localTime) || BusinessTimeZone.IsAmbiguousTime(localTime))
        {
            throw new ArgumentException("O horário local não é válido.", nameof(localTime));
        }

        return TimeZoneInfo.ConvertTimeToUtc(localTime, BusinessTimeZone);
    }

    public DateTime ToLocal(DateTimeOffset utc) => TimeZoneInfo.ConvertTime(utc, BusinessTimeZone).DateTime;

    public bool IsValidBookingStart(DateTime localStart, int durationMinutes)
    {
        if (durationMinutes <= 0 || durationMinutes % 30 != 0 || localStart.Minute % 30 != 0 || localStart.Second != 0 || localStart.Millisecond != 0)
        {
            return false;
        }

        DateTimeOffset start;
        try
        {
            start = ToUtc(localStart);
        }
        catch (ArgumentException)
        {
            return false;
        }

        var localNow = ToLocal(timeProvider.GetUtcNow());
        if (start <= timeProvider.GetUtcNow() || localStart > localNow.AddDays(30))
        {
            return false;
        }

        if (localStart.DayOfWeek is DayOfWeek.Sunday or DayOfWeek.Monday)
        {
            return false;
        }

        var startOfDay = localStart.TimeOfDay;
        var endOfDay = startOfDay + TimeSpan.FromMinutes(durationMinutes);
        var morningStart = startOfDay >= TimeSpan.FromHours(9) && endOfDay <= TimeSpan.FromHours(12);
        var afternoonStart = startOfDay >= TimeSpan.FromHours(13) && endOfDay <= TimeSpan.FromHours(18);
        return morningStart || afternoonStart;
    }

    public static IEnumerable<DateTime> CandidateStarts(DateOnly date)
    {
        if (date.DayOfWeek is DayOfWeek.Sunday or DayOfWeek.Monday)
        {
            yield break;
        }

        for (var time = TimeSpan.FromHours(9); time < TimeSpan.FromHours(12); time += TimeSpan.FromMinutes(30))
        {
            yield return date.ToDateTime(TimeOnly.FromTimeSpan(time), DateTimeKind.Unspecified);
        }

        for (var time = TimeSpan.FromHours(13); time < TimeSpan.FromHours(18); time += TimeSpan.FromMinutes(30))
        {
            yield return date.ToDateTime(TimeOnly.FromTimeSpan(time), DateTimeKind.Unspecified);
        }
    }
}
