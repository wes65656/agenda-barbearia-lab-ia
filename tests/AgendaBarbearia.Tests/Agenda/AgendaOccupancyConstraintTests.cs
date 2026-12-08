using AgendaBarbearia.Agenda;
using AgendaBarbearia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace AgendaBarbearia.Tests.Agenda;

public sealed class AgendaOccupancyConstraintTests
{
    [Fact]
    public async Task Postgres_prevents_overlaps_across_occupancy_kinds_but_allows_adjacent_intervals()
    {
        await using var host = await PostgresApiHost.StartAsync();
        var barberA = await host.CreateAccountAsync("Barber A", $"a-{Guid.NewGuid():N}@example.test", "Barber");
        var barberB = await host.CreateAccountAsync("Barber B", $"b-{Guid.NewGuid():N}@example.test", "Barber");
        var start = new DateTimeOffset(2027, 1, 5, 13, 0, 0, TimeSpan.Zero);

        await InsertAsync(host, AgendaOccupancy.CreateBlock(barberA.Id, start, start.AddMinutes(30)));

        var overlap = AgendaOccupancy.CreateBooking(barberA.Id, start.AddMinutes(15), start.AddMinutes(45),
            Guid.NewGuid(), "Corte", 30, null, "Cliente", "82999999999");
        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => InsertAsync(host, overlap));
        Assert.Equal(PostgresErrorCodes.ExclusionViolation, Assert.IsType<PostgresException>(exception.InnerException).SqlState);

        await InsertAsync(host, AgendaOccupancy.CreateBlock(barberA.Id, start.AddMinutes(30), start.AddMinutes(60)));
        await InsertAsync(host, AgendaOccupancy.CreateBlock(barberB.Id, start, start.AddMinutes(30)));
    }

    [Fact]
    public async Task Released_occupancy_no_longer_blocks_its_interval()
    {
        await using var host = await PostgresApiHost.StartAsync();
        var barber = await host.CreateAccountAsync("Barber", $"b-{Guid.NewGuid():N}@example.test", "Barber");
        var start = new DateTimeOffset(2027, 1, 5, 13, 0, 0, TimeSpan.Zero);
        var block = AgendaOccupancy.CreateBlock(barber.Id, start, start.AddMinutes(30));
        await InsertAsync(host, block);
        await using (var scope = host.Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var stored = await context.AgendaOccupancies.SingleAsync(item => item.Id == block.Id);
            stored.Release(start.AddHours(-1));
            await context.SaveChangesAsync();
        }

        await InsertAsync(host, AgendaOccupancy.CreateBlock(barber.Id, start, start.AddMinutes(30)));
    }

    [Fact]
    public async Task Database_rejects_booking_without_a_duration_snapshot()
    {
        await using var host = await PostgresApiHost.StartAsync();
        var barber = await host.CreateAccountAsync("Barber", $"b-{Guid.NewGuid():N}@example.test", "Barber");
        await using var scope = host.Factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var start = new DateTimeOffset(2027, 1, 5, 13, 0, 0, TimeSpan.Zero);
        var exception = await Assert.ThrowsAsync<PostgresException>(() => context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "AgendaOccupancies"
                ("Id", "BarberId", "StartUtc", "EndUtc", "Kind", "ReleasedAtUtc", "ServiceId", "ServiceName", "ServiceDurationMinutes", "ServicePriceInCents")
            VALUES
                ({Guid.NewGuid()}, {barber.Id}, {start}, {start.AddMinutes(30)}, {"Booking"}, {null}, {Guid.NewGuid()}, {"Corte"}, {null}, {null})
            """));
        Assert.Equal(PostgresErrorCodes.CheckViolation, exception.SqlState);
    }

    [Fact]
    public async Task Database_rejects_booking_without_contact()
    {
        await using var host = await PostgresApiHost.StartAsync();
        var barber = await host.CreateAccountAsync("Barber", $"b-{Guid.NewGuid():N}@example.test", "Barber");
        await using var scope = host.Factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var start = new DateTimeOffset(2027, 1, 5, 13, 0, 0, TimeSpan.Zero);
        var exception = await Assert.ThrowsAsync<PostgresException>(() => context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "AgendaOccupancies"
                ("Id", "BarberId", "StartUtc", "EndUtc", "Kind", "ReleasedAtUtc", "ServiceId", "ServiceName", "ServiceDurationMinutes", "ServicePriceInCents")
            VALUES
                ({Guid.NewGuid()}, {barber.Id}, {start}, {start.AddMinutes(30)}, {"Booking"}, {null}, {Guid.NewGuid()}, {"Corte"}, {30}, {null})
            """));
        Assert.Equal("23514", exception.SqlState);
        Assert.Equal("CK_AgendaOccupancies_BookingContact", exception.ConstraintName);
    }

    [Fact]
    public async Task Database_rejects_booking_interval_that_disagrees_with_service_duration()
    {
        await using var host = await PostgresApiHost.StartAsync();
        var barber = await host.CreateAccountAsync("Barber", $"b-{Guid.NewGuid():N}@example.test", "Barber");
        await using var scope = host.Factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var start = new DateTimeOffset(2027, 1, 5, 13, 0, 0, TimeSpan.Zero);
        var exception = await Assert.ThrowsAsync<PostgresException>(() => context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "AgendaOccupancies"
                ("Id", "BarberId", "StartUtc", "EndUtc", "Kind", "ReleasedAtUtc", "ServiceId", "ServiceName", "ServiceDurationMinutes", "ServicePriceInCents")
            VALUES
                ({Guid.NewGuid()}, {barber.Id}, {start}, {start.AddMinutes(60)}, {"Booking"}, {null}, {Guid.NewGuid()}, {"Corte"}, {30}, {null})
            """));
        Assert.Equal(PostgresErrorCodes.CheckViolation, exception.SqlState);
        Assert.Equal("CK_AgendaOccupancies_DurationMatchesInterval", exception.ConstraintName);
    }

    private static async Task InsertAsync(PostgresApiHost host, AgendaOccupancy occupancy)
    {
        await using var scope = host.Factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        context.AgendaOccupancies.Add(occupancy);
        await context.SaveChangesAsync();
    }
}
