using AgendaBarbearia.Acesso;
using AgendaBarbearia.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AgendaBarbearia.Agenda.Application;

public sealed class AgendaQueries(
    ApplicationDbContext context,
    UserManager<BarberAccount> users,
    BusinessSchedule schedule,
    TimeProvider clock)
{
    public async Task<IReadOnlyList<DateTime>> GetAvailabilityAsync(
        Guid barberId, Guid serviceId, DateOnly date, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var localDate = DateOnly.FromDateTime(schedule.ToLocal(now));
        if (date < localDate || date > localDate.AddDays(30))
        {
            return [];
        }

        var barber = await users.FindByIdAsync(barberId.ToString());
        var service = await context.CatalogServices.AsNoTracking().SingleOrDefaultAsync(item => item.Id == serviceId && item.IsActive, cancellationToken);
        if (barber is null || !barber.IsBookable || !await users.IsInRoleAsync(barber, AccessRoles.Barber) || service is null)
        {
            return [];
        }

        var dayStartLocal = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var dayEndLocal = dayStartLocal.AddDays(1);
        var dayStartUtc = schedule.ToUtc(dayStartLocal);
        var dayEndUtc = schedule.ToUtc(dayEndLocal);
        var occupied = await context.AgendaOccupancies.AsNoTracking()
            .Where(item => item.BarberId == barberId && item.ReleasedAtUtc == null && item.StartUtc < dayEndUtc && item.EndUtc > dayStartUtc)
            .Select(item => new { item.StartUtc, item.EndUtc })
            .ToListAsync(cancellationToken);

        return BusinessSchedule.CandidateStarts(date)
            .Where(local => schedule.IsValidBookingStart(local, service.DurationMinutes))
            .Select(local => new { Local = local, Utc = schedule.ToUtc(local) })
            .Where(slot => occupied.All(item => slot.Utc >= item.EndUtc || slot.Utc.AddMinutes(service.DurationMinutes) <= item.StartUtc))
            .Select(slot => slot.Local)
            .ToArray();
    }

    public async Task<IReadOnlyList<OwnAgendaItem>> GetOwnAgendaAsync(
        Guid barberId, DateOnly date, CancellationToken cancellationToken)
    {
        var from = schedule.ToUtc(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified));
        var until = schedule.ToUtc(date.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified));
        return await context.AgendaOccupancies.AsNoTracking()
            .Where(item => item.BarberId == barberId && item.StartUtc < until && item.EndUtc > from)
            .OrderBy(item => item.StartUtc)
            .Select(item => new OwnAgendaItem(item.Id, item.Kind, item.StartUtc, item.EndUtc,
                item.ServiceName, item.Contact == null ? null : item.Contact.CustomerName,
                item.Contact == null ? null : item.Contact.WhatsApp, item.ReleasedAtUtc))
            .ToListAsync(cancellationToken);
    }
}

public sealed record OwnAgendaItem(Guid Id, OccupancyKind Kind, DateTimeOffset StartUtc, DateTimeOffset EndUtc,
    string? ServiceName, string? CustomerName, string? WhatsApp, DateTimeOffset? ReleasedAtUtc);
