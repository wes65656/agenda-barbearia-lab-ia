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

        var (dayStart, dayEnd) = GetDayBoundsUtc(date);
        var activeOccupancies = await context.AgendaOccupancies.AsNoTracking()
            .Where(item => item.BarberId == barberId &&
                item.ReleasedAtUtc == null &&
                item.StartUtc < dayEnd &&
                item.EndUtc > dayStart)
            .Select(item => new { item.StartUtc, item.EndUtc })
            .ToListAsync(cancellationToken);

        var availableStarts = new List<DateTime>();
        foreach (var localStart in BusinessSchedule.CandidateStarts(date))
        {
            if (!schedule.IsValidBookingStart(localStart, service.DurationMinutes))
            {
                continue;
            }

            var startUtc = schedule.ToUtc(localStart);
            var endUtc = startUtc.AddMinutes(service.DurationMinutes);
            var overlaps = activeOccupancies.Any(item => startUtc < item.EndUtc && endUtc > item.StartUtc);
            if (!overlaps)
            {
                availableStarts.Add(localStart);
            }
        }

        return availableStarts;
    }

    public async Task<IReadOnlyList<OwnAgendaItem>> GetOwnAgendaAsync(
        Guid barberId, DateOnly date, CancellationToken cancellationToken)
    {
        var (from, until) = GetDayBoundsUtc(date);
        return await context.AgendaOccupancies.AsNoTracking()
            .Where(item => item.BarberId == barberId && item.StartUtc < until && item.EndUtc > from)
            .OrderBy(item => item.StartUtc)
            .Select(item => new OwnAgendaItem(item.Id, item.Kind, item.StartUtc, item.EndUtc,
                item.ServiceName, item.Contact == null ? null : item.Contact.CustomerName,
                item.Contact == null ? null : item.Contact.WhatsApp, item.ReleasedAtUtc))
            .ToListAsync(cancellationToken);
    }

    private (DateTimeOffset Start, DateTimeOffset End) GetDayBoundsUtc(DateOnly date)
    {
        var localMidnight = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return (schedule.ToUtc(localMidnight), schedule.ToUtc(localMidnight.AddDays(1)));
    }
}

public sealed record OwnAgendaItem(Guid Id, OccupancyKind Kind, DateTimeOffset StartUtc, DateTimeOffset EndUtc,
    string? ServiceName, string? CustomerName, string? WhatsApp, DateTimeOffset? ReleasedAtUtc);
