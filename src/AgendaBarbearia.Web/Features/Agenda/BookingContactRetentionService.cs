using AgendaBarbearia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AgendaBarbearia.Web.Features.Agenda;

public sealed class BookingContactRetentionService(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<BookingContactRetentionService> logger) : BackgroundService
{
    private static readonly TimeSpan Retention = TimeSpan.FromDays(90);
    private static readonly TimeSpan CleanupInterval = TimeSpan.FromHours(24);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(5);

    public async Task<int> DeleteExpiredContactsAsync(CancellationToken cancellationToken = default)
    {
        var cutoff = timeProvider.GetUtcNow() - Retention;
        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await context.BookingContacts
            .Where(contact => (contact.Occupancy.ReleasedAtUtc ?? contact.Occupancy.EndUtc) <= cutoff)
            .ExecuteDeleteAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var nextDelay = await TryDeleteExpiredContactsAsync(stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(nextDelay, timeProvider, stoppingToken);
            nextDelay = await TryDeleteExpiredContactsAsync(stoppingToken);
        }
    }

    private async Task<TimeSpan> TryDeleteExpiredContactsAsync(CancellationToken cancellationToken)
    {
        try
        {
            await DeleteExpiredContactsAsync(cancellationToken);
            return CleanupInterval;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "A limpeza periódica de contatos de reserva falhou; uma nova tentativa ocorrerá no próximo ciclo.");
            return RetryDelay;
        }
    }
}
