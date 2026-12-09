using System.Data.Common;
using AgendaBarbearia.Agenda;
using AgendaBarbearia.Agenda.Application;
using AgendaBarbearia.Catalogo.EntityConfigurations;
using AgendaBarbearia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace AgendaBarbearia.Tests.Agenda;

public sealed class ReleaseAgendaOccupancyTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 5, 15, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public async Task Booking_can_be_cancelled_only_before_its_end(int endMinutesFromNow, bool expected)
    {
        await using var host = await PostgresApiHost.StartAsync();
        var barber = await host.CreateAccountAsync("Barbeiro", "barber@example.test", "Barber");
        var booking = CreateBooking(barber.Id, Now.AddMinutes(endMinutesFromNow));
        await using var scope = host.Factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        context.AgendaOccupancies.Add(booking);
        await context.SaveChangesAsync();

        var release = new ReleaseAgendaOccupancy(context, new FixedClock(Now.ToOffset(TimeSpan.FromHours(-3))));
        Assert.Equal(expected, await release.CancelBookingAsync(barber.Id, booking.Id, CancellationToken.None));

        var stored = await context.AgendaOccupancies.AsNoTracking().SingleAsync(item => item.Id == booking.Id);
        Assert.Equal(expected ? Now : (DateTimeOffset?)null, stored.ReleasedAtUtc);
    }

    [Theory]
    [InlineData(OccupancyKind.Booking)]
    [InlineData(OccupancyKind.Block)]
    public async Task Only_one_concurrent_request_releases_an_occupancy(OccupancyKind kind)
    {
        await using var host = await PostgresApiHost.StartAsync();
        var barber = await host.CreateAccountAsync("Barbeiro", "barber@example.test", "Barber");
        var occupancy = kind == OccupancyKind.Booking
            ? CreateBooking(barber.Id, Now.AddMinutes(15))
            : AgendaOccupancy.CreateBlock(barber.Id, Now.AddHours(-2), Now.AddHours(-1));
        await using var scope = host.Factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        context.AgendaOccupancies.Add(occupancy);
        await context.SaveChangesAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(context.Database.GetConnectionString())
            .AddInterceptors(new ConcurrentUpdateGate())
            .Options;
        await using var firstContext = new ApplicationDbContext(options);
        await using var secondContext = new ApplicationDbContext(options);
        var firstTime = Now;
        var secondTime = Now.AddSeconds(1);
        var firstRelease = new ReleaseAgendaOccupancy(firstContext, new FixedClock(firstTime));
        var secondRelease = new ReleaseAgendaOccupancy(secondContext, new FixedClock(secondTime));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        Task<bool> ReleaseAsync(ReleaseAgendaOccupancy release) => kind == OccupancyKind.Booking
            ? release.CancelBookingAsync(barber.Id, occupancy.Id, timeout.Token)
            : release.RemoveBlockAsync(barber.Id, occupancy.Id, timeout.Token);

        var results = await Task.WhenAll(ReleaseAsync(firstRelease), ReleaseAsync(secondRelease));
        Assert.Single(results, released => released);

        var stored = await context.AgendaOccupancies.AsNoTracking().SingleAsync(item => item.Id == occupancy.Id);
        Assert.Equal(results[0] ? firstTime : secondTime, stored.ReleasedAtUtc);
    }

    private static AgendaOccupancy CreateBooking(Guid barberId, DateTimeOffset endUtc) =>
        AgendaOccupancy.CreateBooking(barberId, endUtc.AddMinutes(-30), endUtc,
            CatalogServiceConfiguration.HaircutId, "Corte", 30, null, "Cliente", "5582999999999");

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class ConcurrentUpdateGate : DbCommandInterceptor
    {
        private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _waiting;

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            await WaitForBothUpdatesAsync(command, cancellationToken);
            return result;
        }

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            await WaitForBothUpdatesAsync(command, cancellationToken);
            return result;
        }

        private async Task WaitForBothUpdatesAsync(DbCommand command, CancellationToken cancellationToken)
        {
            if (command.CommandText.StartsWith("UPDATE ", StringComparison.Ordinal))
            {
                if (Interlocked.Increment(ref _waiting) == 2)
                {
                    _ready.SetResult();
                }

                await _ready.Task.WaitAsync(cancellationToken);
            }
        }
    }
}
