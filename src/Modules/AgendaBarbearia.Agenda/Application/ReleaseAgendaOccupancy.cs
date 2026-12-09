using AgendaBarbearia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AgendaBarbearia.Agenda.Application;

public sealed class ReleaseAgendaOccupancy(ApplicationDbContext context, TimeProvider clock)
{
    public Task<bool> RemoveBlockAsync(Guid barberId, Guid id, CancellationToken cancellationToken) =>
        ExecuteAsync(barberId, id, OccupancyKind.Block, cancellationToken);

    public Task<bool> CancelBookingAsync(Guid barberId, Guid id, CancellationToken cancellationToken) =>
        ExecuteAsync(barberId, id, OccupancyKind.Booking, cancellationToken);

    private async Task<bool> ExecuteAsync(Guid barberId, Guid id, OccupancyKind kind, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().ToUniversalTime();
        var occupancies = context.AgendaOccupancies.Where(
            item => item.Id == id && item.BarberId == barberId && item.Kind == kind && item.ReleasedAtUtc == null);
        if (kind == OccupancyKind.Booking)
        {
            occupancies = occupancies.Where(item => item.EndUtc > now);
        }

        var released = await occupancies.ExecuteUpdateAsync(
            setters => setters.SetProperty(item => item.ReleasedAtUtc, now),
            cancellationToken);
        return released == 1;
    }
}
