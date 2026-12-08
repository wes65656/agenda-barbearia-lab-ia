using AgendaBarbearia.Agenda;

namespace AgendaBarbearia.Tests.Agenda;

public sealed class BusinessScheduleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);
    private readonly BusinessSchedule _schedule = new(new FixedTimeProvider(Now));

    [Theory]
    [InlineData(2026, 12, 8, 9, 0, 30, true)]
    [InlineData(2026, 12, 8, 11, 30, 30, true)]
    [InlineData(2026, 12, 8, 11, 30, 60, false)]
    [InlineData(2026, 12, 8, 12, 0, 30, false)]
    [InlineData(2026, 12, 8, 13, 0, 60, true)]
    [InlineData(2026, 12, 8, 17, 30, 30, true)]
    [InlineData(2026, 12, 8, 17, 30, 60, false)]
    [InlineData(2026, 12, 8, 17, 30, 420, false)]
    [InlineData(2026, 12, 8, 18, 30, 360, false)]
    [InlineData(2026, 12, 8, 9, 0, 960, false)]
    [InlineData(2026, 12, 8, 9, 0, 1440, false)]
    [InlineData(2026, 12, 8, 9, 0, 1470, false)]
    [InlineData(2026, 12, 8, 13, 0, 300, true)]
    [InlineData(2026, 12, 7, 10, 0, 30, false)]
    [InlineData(2026, 12, 6, 10, 0, 30, false)]
    public void Booking_start_obeys_business_schedule(int year, int month, int day, int hour, int minute, int duration, bool expected)
    {
        var local = new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Unspecified);
        Assert.Equal(expected, _schedule.IsValidBookingStart(local, duration));
    }

    [Fact]
    public void Candidate_starts_exclude_lunch_and_close_at_1730()
    {
        var starts = BusinessSchedule.CandidateStarts(new DateOnly(2026, 12, 8)).ToArray();
        Assert.Equal(16, starts.Length);
        Assert.DoesNotContain(starts, time => time.Hour == 12);
        Assert.DoesNotContain(starts, time => time.Hour == 18);
        Assert.Equal(new TimeOnly(17, 30), TimeOnly.FromDateTime(starts[^1]));
    }

    [Fact]
    public void Booking_must_be_future_and_at_or_before_exactly_thirty_days()
    {
        var schedule = new BusinessSchedule(new FixedTimeProvider(new DateTimeOffset(2026, 12, 8, 16, 0, 0, TimeSpan.Zero)));
        Assert.False(schedule.IsValidBookingStart(new DateTime(2026, 12, 8, 10, 0, 0, DateTimeKind.Unspecified), 30));
        Assert.True(schedule.IsValidBookingStart(new DateTime(2027, 1, 7, 13, 0, 0, DateTimeKind.Unspecified), 30));
        Assert.False(schedule.IsValidBookingStart(new DateTime(2027, 1, 7, 13, 30, 0, DateTimeKind.Unspecified), 30));
        Assert.False(schedule.IsValidBookingStart(new DateTime(2026, 12, 9, 13, 15, 0, DateTimeKind.Unspecified), 30));
    }

    private sealed class FixedTimeProvider(DateTimeOffset value) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => value;
    }
}
