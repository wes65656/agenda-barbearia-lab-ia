using AgendaBarbearia.Acesso;
using AgendaBarbearia.Agenda;
using AgendaBarbearia.Infrastructure.Persistence;
using AgendaBarbearia.Web.Endpoints;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.RateLimiting;
using Npgsql;

namespace AgendaBarbearia.Web.Features.Agenda;

public static class AgendaEndpoints
{
    public static RouteGroupBuilder MapAgendaEndpoints(this RouteGroupBuilder api)
    {
        var agenda = api.MapGroup("/agenda");
        agenda.MapGet("/availability", GetAvailabilityAsync);
        agenda.MapPost("/bookings", CreateBookingAsync).RequireRateLimiting(AgendaRegistration.BookingIpPolicy);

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
        CreateBookingRequest request, CreateBooking booking, CancellationToken cancellationToken)
    {
        var result = await booking.ExecuteAsync(request.BarberId, request.ServiceId, request.StartLocal,
            request.CustomerName, request.WhatsApp, cancellationToken);
        return result switch
        {
            { Status: BookingStatus.Created, Receipt: { } receipt } =>
                TypedResults.Created($"/api/agenda/bookings/{receipt.Id}", new BookingCreatedResponse(
                    receipt.Id, receipt.BarberName, receipt.ServiceName,
                    receipt.StartLocal.ToString("yyyy-MM-dd'T'HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                    receipt.EndLocal.ToString("yyyy-MM-dd'T'HH:mm", System.Globalization.CultureInfo.InvariantCulture))),
            { Status: BookingStatus.InvalidPhone } => Invalid("whatsApp", "Informe um WhatsApp brasileiro válido com DDD."),
            { Status: BookingStatus.InvalidRequest } => Invalid("request", "Dados da reserva inválidos."),
            { Status: BookingStatus.InvalidTime } => Invalid("startLocal", "O horário não está disponível para agendamento."),
            { Status: BookingStatus.Unavailable } => TypedResults.NotFound(new ApiErrorResponse("booking_unavailable")),
            { Status: BookingStatus.Conflict } => TypedResults.Conflict(new ApiErrorResponse("slot_unavailable")),
            { Status: BookingStatus.RateLimited } => RateLimited("booking_rate_limited"),
            { Status: BookingStatus.QuotaExceeded } => RateLimited("booking_quota_exceeded"),
            _ => throw new InvalidOperationException("Unexpected booking result.")
        };

        static IResult Invalid(string field, string message) =>
            TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });

        static IResult RateLimited(string code) =>
            TypedResults.Json(new ApiErrorResponse(code), statusCode: StatusCodes.Status429TooManyRequests);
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
