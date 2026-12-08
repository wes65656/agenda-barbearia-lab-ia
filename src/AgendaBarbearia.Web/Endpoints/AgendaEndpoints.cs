using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using AgendaBarbearia.Acesso;
using AgendaBarbearia.Agenda;
using AgendaBarbearia.Catalogo;
using AgendaBarbearia.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.RateLimiting;
using Npgsql;

namespace AgendaBarbearia.Web.Endpoints;

public static class AgendaEndpoints
{
    public static RouteGroupBuilder MapAgendaEndpoints(this RouteGroupBuilder api)
    {
        var agenda = api.MapGroup("/agenda");
        agenda.MapGet("/availability", GetAvailabilityAsync);
        agenda.MapPost("/bookings", CreateBookingAsync).RequireRateLimiting("booking-ip");

        var own = agenda.MapGroup("/me").RequireAuthorization(policy => policy.RequireRole(AccessRoles.Barber));
        own.MapGet("", GetOwnAgendaAsync);
        own.MapPost("/blocks", CreateBlockAsync);
        own.MapDelete("/blocks/{id:guid}", DeleteBlockAsync);
        own.MapPost("/bookings/{id:guid}/cancel", CancelBookingAsync);
        return api;
    }

    private static async Task<Ok<AvailabilityResponse>> GetAvailabilityAsync(
        Guid barberId, Guid serviceId, DateOnly date, ApplicationDbContext context,
        UserManager<BarberAccount> users, BusinessSchedule schedule, TimeProvider clock, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var localDate = DateOnly.FromDateTime(schedule.ToLocal(now));
        if (date < localDate || date > localDate.AddDays(30))
        {
            return TypedResults.Ok(new AvailabilityResponse([]));
        }

        var barber = await users.FindByIdAsync(barberId.ToString());
        var service = await context.CatalogServices.AsNoTracking().SingleOrDefaultAsync(item => item.Id == serviceId && item.IsActive, cancellationToken);
        if (barber is null || !barber.IsBookable || !await users.IsInRoleAsync(barber, AccessRoles.Barber) || service is null)
        {
            return TypedResults.Ok(new AvailabilityResponse([]));
        }

        var dayStartLocal = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var dayEndLocal = dayStartLocal.AddDays(1);
        var dayStartUtc = schedule.ToUtc(dayStartLocal);
        var dayEndUtc = schedule.ToUtc(dayEndLocal);
        var occupied = await context.AgendaOccupancies.AsNoTracking()
            .Where(item => item.BarberId == barberId && item.ReleasedAtUtc == null && item.StartUtc < dayEndUtc && item.EndUtc > dayStartUtc)
            .Select(item => new { item.StartUtc, item.EndUtc })
            .ToListAsync(cancellationToken);

        var starts = BusinessSchedule.CandidateStarts(date)
            .Where(local => schedule.IsValidBookingStart(local, service.DurationMinutes))
            .Select(local => new { Local = local, Utc = schedule.ToUtc(local) })
            .Where(slot => occupied.All(item => slot.Utc >= item.EndUtc || slot.Utc.AddMinutes(service.DurationMinutes) <= item.StartUtc))
            .Select(slot => slot.Local.ToString("yyyy-MM-dd'T'HH:mm", System.Globalization.CultureInfo.InvariantCulture))
            .ToArray();
        return TypedResults.Ok(new AvailabilityResponse(starts));
    }

    private static async Task<IResult> CreateBookingAsync(
        CreateBookingRequest request, HttpContext httpContext, ApplicationDbContext context,
        UserManager<BarberAccount> users, BusinessSchedule schedule, TimeProvider clock,
        BookingAbuseGuard abuseGuard, CancellationToken cancellationToken)
    {
        var name = request.CustomerName?.Trim();
        var whatsApp = BookingAbuseGuard.NormalizeWhatsApp(request.WhatsApp);
        if (whatsApp is null)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["whatsApp"] = ["Informe um WhatsApp brasileiro válido com DDD."] });
        }
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120 ||
            !DateTime.TryParseExact(request.StartLocal, "yyyy-MM-dd'T'HH:mm", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var localStart))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["request"] = ["Dados da reserva inválidos."] });
        }
        localStart = DateTime.SpecifyKind(localStart, DateTimeKind.Unspecified);

        var barber = await users.FindByIdAsync(request.BarberId.ToString());
        var service = await context.CatalogServices.SingleOrDefaultAsync(item => item.Id == request.ServiceId && item.IsActive, cancellationToken);
        if (barber is null || !barber.IsBookable || !await users.IsInRoleAsync(barber, AccessRoles.Barber) || service is null)
        {
            return TypedResults.NotFound(new ApiErrorResponse("booking_unavailable"));
        }
        if (!schedule.IsValidBookingStart(localStart, service.DurationMinutes))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["startLocal"] = ["O horário não está disponível para agendamento."] });
        }
        if (!abuseGuard.TryRecordPhoneAttempt(whatsApp, clock.GetUtcNow()))
        {
            return TypedResults.Json(new ApiErrorResponse("booking_rate_limited"), statusCode: StatusCodes.Status429TooManyRequests);
        }

        var startUtc = schedule.ToUtc(localStart);
        var endUtc = startUtc.AddMinutes(service.DurationMinutes);
        var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var lockId = abuseGuard.GetPhoneLockId(whatsApp);
            await context.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({lockId})", cancellationToken);
            if (!schedule.IsValidBookingStart(localStart, service.DurationMinutes))
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.Conflict(new ApiErrorResponse("slot_unavailable"));
            }
            var activeForPhone = await context.BookingContacts
                .Where(contact => contact.WhatsApp == whatsApp && contact.Occupancy.ReleasedAtUtc == null && contact.Occupancy.EndUtc > clock.GetUtcNow())
                .CountAsync(cancellationToken);
            if (activeForPhone >= 3)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TypedResults.Json(new ApiErrorResponse("booking_quota_exceeded"), statusCode: StatusCodes.Status429TooManyRequests);
            }

            var occupancy = AgendaOccupancy.CreateBooking(barber.Id, startUtc, endUtc, service.Id, service.Name,
                service.DurationMinutes, service.PriceInCents, name, whatsApp);
            context.AgendaOccupancies.Add(occupancy);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return TypedResults.Created($"/api/agenda/bookings/{occupancy.Id}", new BookingCreatedResponse(
                occupancy.Id, barber.DisplayName, service.Name,
                schedule.ToLocal(startUtc).ToString("yyyy-MM-dd'T'HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                schedule.ToLocal(endUtc).ToString("yyyy-MM-dd'T'HH:mm", System.Globalization.CultureInfo.InvariantCulture)));
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.ExclusionViolation })
        {
            await transaction.RollbackAsync(cancellationToken);
            return TypedResults.Conflict(new ApiErrorResponse("slot_unavailable"));
        }
        finally
        {
            await transaction.DisposeAsync();
        }
    }

    private static async Task<IResult> GetOwnAgendaAsync(
        DateOnly date, HttpContext httpContext, ApplicationDbContext context, BusinessSchedule schedule,
        UserManager<BarberAccount> users, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(users.GetUserId(httpContext.User), out var barberId))
        {
            return TypedResults.Unauthorized();
        }
        if (date == DateOnly.MaxValue)
        {
            return TypedResults.BadRequest(new ApiErrorResponse("invalid_date"));
        }
        var from = schedule.ToUtc(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified));
        var until = schedule.ToUtc(date.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified));
        var items = await context.AgendaOccupancies.AsNoTracking()
            .Where(item => item.BarberId == barberId && item.StartUtc < until && item.EndUtc > from)
            .OrderBy(item => item.StartUtc)
            .Select(item => new OwnAgendaItemResponse(item.Id, item.Kind.ToString(), item.StartUtc, item.EndUtc,
                item.ServiceName, item.Contact == null ? null : item.Contact.CustomerName,
                item.Contact == null ? null : item.Contact.WhatsApp, item.ReleasedAtUtc))
            .ToListAsync(cancellationToken);
        return TypedResults.Ok<IReadOnlyList<OwnAgendaItemResponse>>(items);
    }

    private static async Task<IResult> CreateBlockAsync(
        CreateBlockRequest request, HttpContext httpContext, ApplicationDbContext context, BusinessSchedule schedule,
        TimeProvider clock, UserManager<BarberAccount> users, CancellationToken cancellationToken)
    {
        if (!TryLocal(request.StartLocal, out var startLocal) || !TryLocal(request.EndLocal, out var endLocal) ||
            startLocal.Minute % 30 != 0 || endLocal.Minute % 30 != 0 || startLocal <= schedule.ToLocal(clock.GetUtcNow()) || endLocal <= startLocal)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["interval"] = ["Informe um período futuro válido, alinhado a intervalos de 30 minutos."] });
        }
        var barberId = Guid.Parse(users.GetUserId(httpContext.User)!);
        DateTimeOffset startUtc;
        DateTimeOffset endUtc;
        try
        {
            startUtc = schedule.ToUtc(startLocal);
            endUtc = schedule.ToUtc(endLocal);
        }
        catch (ArgumentException)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["interval"] = ["O período contém um horário local inválido."] });
        }
        var block = AgendaOccupancy.CreateBlock(barberId, startUtc, endUtc);
        context.AgendaOccupancies.Add(block);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return TypedResults.Created($"/api/agenda/me/blocks/{block.Id}", new BlockResponse(block.Id, block.StartUtc, block.EndUtc));
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.ExclusionViolation })
        {
            return TypedResults.Conflict(new ApiErrorResponse("slot_unavailable"));
        }
    }

    private static async Task<IResult> DeleteBlockAsync(
        Guid id, HttpContext httpContext, ApplicationDbContext context, TimeProvider clock, UserManager<BarberAccount> users,
        CancellationToken cancellationToken)
    {
        var barberId = Guid.Parse(users.GetUserId(httpContext.User)!);
        var block = await context.AgendaOccupancies.SingleOrDefaultAsync(item => item.Id == id && item.BarberId == barberId && item.Kind == OccupancyKind.Block && item.ReleasedAtUtc == null, cancellationToken);
        if (block is null)
        {
            return TypedResults.NotFound();
        }
        block.Release(clock.GetUtcNow());
        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> CancelBookingAsync(
        Guid id, HttpContext httpContext, ApplicationDbContext context, TimeProvider clock, UserManager<BarberAccount> users,
        CancellationToken cancellationToken)
    {
        var barberId = Guid.Parse(users.GetUserId(httpContext.User)!);
        var booking = await context.AgendaOccupancies.SingleOrDefaultAsync(item => item.Id == id && item.BarberId == barberId && item.Kind == OccupancyKind.Booking && item.ReleasedAtUtc == null, cancellationToken);
        if (booking is null)
        {
            return TypedResults.NotFound();
        }
        booking.Release(clock.GetUtcNow());
        await context.SaveChangesAsync(cancellationToken);
        return TypedResults.NoContent();
    }

    private static bool TryLocal(string? value, out DateTime local) => DateTime.TryParseExact(value, "yyyy-MM-dd'T'HH:mm",
        System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out local)
        && SetUnspecified(ref local);

    private static bool SetUnspecified(ref DateTime value)
    {
        value = DateTime.SpecifyKind(value, DateTimeKind.Unspecified);
        return true;
    }

    public sealed record AvailabilityResponse(IReadOnlyList<string> StartsLocal);
    public sealed record CreateBookingRequest(Guid BarberId, Guid ServiceId, string? StartLocal, string? CustomerName, string? WhatsApp);
    public sealed record BookingCreatedResponse(Guid Id, string BarberName, string ServiceName, string StartLocal, string EndLocal);
    public sealed record CreateBlockRequest(string? StartLocal, string? EndLocal);
    public sealed record BlockResponse(Guid Id, DateTimeOffset StartUtc, DateTimeOffset EndUtc);
    public sealed record OwnAgendaItemResponse(Guid Id, string Kind, DateTimeOffset StartUtc, DateTimeOffset EndUtc,
        string? ServiceName, string? CustomerName, string? WhatsApp, DateTimeOffset? ReleasedAtUtc);
}

public sealed class BookingAbuseGuard
{
    private static readonly Regex BrazilianPhone = new(
        @"\A(?:\+?55|0)?([1-9][0-9](?:[2-5][0-9]{7}|9[0-9]{8}))\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private readonly byte[] _key = RandomNumberGenerator.GetBytes(32);
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, AttemptWindow> _attempts = new();
    private readonly object _attemptGate = new();

    public bool TryRecordPhoneAttempt(string phone, DateTimeOffset now)
    {
        var key = GetPhoneKey(phone);
        lock (_attemptGate)
        {
            foreach (var expired in _attempts.Where(pair => now - pair.Value.StartedAt >= TimeSpan.FromMinutes(10)).Select(pair => pair.Key).ToArray())
            {
                _attempts.TryRemove(expired, out _);
            }

            if (!_attempts.ContainsKey(key) && _attempts.Count >= 10_000)
            {
                return false;
            }

            var window = _attempts.AddOrUpdate(key, _ => new AttemptWindow(now, 1), (_, old) => new AttemptWindow(old.StartedAt, old.Count + 1));
            return window.Count <= 5;
        }
    }

    public long GetPhoneLockId(string phone)
    {
        var hash = HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(phone));
        return System.Buffers.Binary.BinaryPrimitives.ReadInt64BigEndian(hash);
    }

    private string GetPhoneKey(string phone) => Convert.ToHexString(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(phone)));

    public static string? NormalizeWhatsApp(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 64)
        {
            return null;
        }

        var compact = new string(value.Where(character => !char.IsWhiteSpace(character) &&
            character is not ('(' or ')' or '-' or '.')).ToArray());
        var match = BrazilianPhone.Match(compact);
        return match.Success ? "55" + match.Groups[1].Value : null;
    }

    private sealed record AttemptWindow(DateTimeOffset StartedAt, int Count);
}
