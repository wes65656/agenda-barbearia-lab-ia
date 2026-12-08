using System.Data;
using System.Globalization;
using AgendaBarbearia.Acesso;
using AgendaBarbearia.Agenda;
using AgendaBarbearia.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AgendaBarbearia.Web.Features.Agenda;

internal sealed class CreateBooking(
    ApplicationDbContext context,
    UserManager<BarberAccount> users,
    BusinessSchedule schedule,
    TimeProvider clock,
    BookingAbuseGuard abuseGuard)
{
    public async Task<BookingResult> ExecuteAsync(
        Guid barberId, Guid serviceId, string? startLocal, string? customerName, string? phone,
        CancellationToken cancellationToken)
    {
        var whatsApp = BookingAbuseGuard.NormalizeWhatsApp(phone);
        if (whatsApp is null)
        {
            return new(BookingStatus.InvalidPhone);
        }

        var name = customerName?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120 ||
            !DateTime.TryParseExact(startLocal, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var localStart))
        {
            return new(BookingStatus.InvalidRequest);
        }

        var barber = await users.FindByIdAsync(barberId.ToString());
        var service = await context.CatalogServices.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == serviceId && item.IsActive, cancellationToken);
        if (barber is null || !barber.IsBookable || !await users.IsInRoleAsync(barber, AccessRoles.Barber) || service is null)
        {
            return new(BookingStatus.Unavailable);
        }

        if (!schedule.IsValidBookingStart(localStart, service.DurationMinutes))
        {
            return new(BookingStatus.InvalidTime);
        }

        if (!abuseGuard.TryRecordPhoneAttempt(whatsApp, clock.GetUtcNow()))
        {
            return new(BookingStatus.RateLimited);
        }

        var startUtc = schedule.ToUtc(localStart);
        var endUtc = startUtc.AddMinutes(service.DurationMinutes);
        // Read committed takes a fresh snapshot for the count after waiting on the shared lock.
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended('agenda.booking.quota:' || {whatsApp}, 0))", cancellationToken);
            if (!schedule.IsValidBookingStart(localStart, service.DurationMinutes))
            {
                return new(BookingStatus.Conflict);
            }

            var now = clock.GetUtcNow();
            var activeForPhone = await context.BookingContacts
                .CountAsync(contact => contact.WhatsApp == whatsApp && contact.Occupancy.ReleasedAtUtc == null &&
                    contact.Occupancy.EndUtc > now, cancellationToken);
            if (activeForPhone >= 3)
            {
                return new(BookingStatus.QuotaExceeded);
            }

            var occupancy = AgendaOccupancy.CreateBooking(barber.Id, startUtc, endUtc, service.Id, service.Name,
                service.DurationMinutes, service.PriceInCents, name, whatsApp);
            context.AgendaOccupancies.Add(occupancy);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new(BookingStatus.Created,
                new(occupancy.Id, barber.DisplayName, service.Name, schedule.ToLocal(startUtc), schedule.ToLocal(endUtc)));
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.ExclusionViolation })
        {
            return new(BookingStatus.Conflict);
        }
    }
}

internal enum BookingStatus
{
    Created,
    InvalidPhone,
    InvalidRequest,
    InvalidTime,
    Unavailable,
    Conflict,
    RateLimited,
    QuotaExceeded
}

internal sealed record BookingResult(BookingStatus Status, BookingReceipt? Receipt = null);

internal sealed record BookingReceipt(Guid Id, string BarberName, string ServiceName, DateTime StartLocal, DateTime EndLocal);
