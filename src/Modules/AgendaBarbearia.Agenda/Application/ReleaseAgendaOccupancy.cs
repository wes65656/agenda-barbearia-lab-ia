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
        var occupancy = await context.AgendaOccupancies.SingleOrDefaultAsync(
            item => item.Id == id && item.BarberId == barberId && item.Kind == kind && item.ReleasedAtUtc == null,
            cancellationToken);
        if (occupancy is null)
        {
            return false;
        }

        occupancy.Release(clock.GetUtcNow());
        await context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
