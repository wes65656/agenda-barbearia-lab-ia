namespace AgendaBarbearia.Agenda;

public sealed class BusinessSchedule(TimeProvider timeProvider)
{
    public const string TimeZoneId = "America/Maceio";
    private const int SlotMinutes = 30;
    private static readonly TimeSpan SlotInterval = TimeSpan.FromMinutes(SlotMinutes);
    private static readonly TimeZoneInfo BusinessTimeZone = TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);
    private static readonly (TimeSpan Start, TimeSpan End)[] WorkWindows =
    [
        (TimeSpan.FromHours(9), TimeSpan.FromHours(12)),
        (TimeSpan.FromHours(13), TimeSpan.FromHours(18))
    ];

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
        if (durationMinutes <= 0 || durationMinutes % SlotMinutes != 0 ||
            localStart.Minute % SlotMinutes != 0 || localStart.Second != 0 || localStart.Millisecond != 0)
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

        if (!IsWorkday(localStart.DayOfWeek))
        {
            return false;
        }

        var startOfDay = localStart.TimeOfDay;
        var endOfDay = startOfDay + TimeSpan.FromMinutes(durationMinutes);
        return WorkWindows.Any(window => startOfDay >= window.Start && endOfDay <= window.End);
    }

    public static IEnumerable<DateTime> CandidateStarts(DateOnly date)
    {
        if (!IsWorkday(date.DayOfWeek))
        {
            yield break;
        }

        foreach (var window in WorkWindows)
        {
            for (var time = window.Start; time < window.End; time += SlotInterval)
            {
                yield return date.ToDateTime(TimeOnly.FromTimeSpan(time), DateTimeKind.Unspecified);
            }
        }
    }

    private static bool IsWorkday(DayOfWeek day) => day is not (DayOfWeek.Sunday or DayOfWeek.Monday);
}
