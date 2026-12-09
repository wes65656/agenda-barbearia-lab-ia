using System.Globalization;
using AgendaBarbearia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AgendaBarbearia.Agenda.Application;

public sealed class CreateBlock(ApplicationDbContext context, BusinessSchedule schedule, TimeProvider clock)
{
    public async Task<BlockResult> ExecuteAsync(
        Guid barberId, string? start, string? end, CancellationToken cancellationToken)
    {
        if (!TryLocal(start, out var startLocal) || !TryLocal(end, out var endLocal) ||
            startLocal.Minute % 30 != 0 || endLocal.Minute % 30 != 0 ||
            startLocal <= schedule.ToLocal(clock.GetUtcNow()) || endLocal <= startLocal)
        {
            return new(BlockStatus.InvalidInterval);
        }

        DateTimeOffset startUtc;
        DateTimeOffset endUtc;
        try
        {
            startUtc = schedule.ToUtc(startLocal);
            endUtc = schedule.ToUtc(endLocal);
        }
        catch (ArgumentException)
        {
            return new(BlockStatus.InvalidLocalTime);
        }

        var block = AgendaOccupancy.CreateBlock(barberId, startUtc, endUtc);
        context.AgendaOccupancies.Add(block);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return new(BlockStatus.Created, new(block.Id, block.StartUtc, block.EndUtc));
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.ExclusionViolation })
        {
            return new(BlockStatus.Conflict);
        }
    }

    private static bool TryLocal(string? value, out DateTime local) =>
        DateTime.TryParseExact(value, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out local);
}

public enum BlockStatus
{
    Created,
    InvalidInterval,
    InvalidLocalTime,
    Conflict
}

public sealed record BlockResult(BlockStatus Status, BlockReceipt? Receipt = null);

public sealed record BlockReceipt(Guid Id, DateTimeOffset StartUtc, DateTimeOffset EndUtc);
