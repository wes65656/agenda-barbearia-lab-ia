using AgendaBarbearia.Agenda;
using AgendaBarbearia.Catalogo.EntityConfigurations;
using AgendaBarbearia.Infrastructure.Persistence;
using AgendaBarbearia.Web.Features.Agenda;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgendaBarbearia.Tests.Agenda;

public sealed class BookingContactRetentionTests
{
    [Fact]
    public async Task Retention_removes_expired_contacts_and_preserves_recent_contact_and_occupancy()
    {
        await using var host = await PostgresApiHost.StartAsync();
        var barber = await host.CreateAccountAsync("Barber", $"b-{Guid.NewGuid():N}@example.test", "Barber");
        var now = DateTimeOffset.UtcNow;
        var expiredStart = now.AddDays(-100);
        var expired = AgendaOccupancy.CreateBooking(barber.Id, expiredStart, expiredStart.AddMinutes(30),
            CatalogServiceConfiguration.HaircutId, "Corte", 30, null, "Antigo", "82999990000");
        var recent = AgendaOccupancy.CreateBooking(barber.Id, now.AddDays(-2), now.AddDays(-2).AddMinutes(30),
            CatalogServiceConfiguration.HaircutId, "Corte", 30, null, "Recente", "82999991111");
        var cancelled = AgendaOccupancy.CreateBooking(barber.Id, now.AddDays(200), now.AddDays(200).AddMinutes(30),
            CatalogServiceConfiguration.HaircutId, "Corte", 30, null, "Cancelado", "82999992222");
        cancelled.Release(now.AddDays(-100));
        await using (var scope = host.Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            context.AgendaOccupancies.AddRange(expired, recent, cancelled);
            await context.SaveChangesAsync();
        }

        var service = host.Factory.Services.GetRequiredService<BookingContactRetentionService>();
        var deleted = await service.DeleteExpiredContactsAsync();
        Assert.Equal(2, deleted);

        await using var verifyScope = host.Factory.Services.CreateAsyncScope();
        var verify = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(3, await verify.AgendaOccupancies.CountAsync());
        Assert.Null(await verify.BookingContacts.SingleOrDefaultAsync(contact => contact.OccupancyId == expired.Id));
        Assert.NotNull(await verify.BookingContacts.SingleOrDefaultAsync(contact => contact.OccupancyId == recent.Id));
        Assert.Null(await verify.BookingContacts.SingleOrDefaultAsync(contact => contact.OccupancyId == cancelled.Id));
    }
}
