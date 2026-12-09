using AgendaBarbearia.Acesso;
using AgendaBarbearia.Agenda.Application;
using AgendaBarbearia.Web.Endpoints;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;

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
        Guid barberId, Guid serviceId, DateOnly date, AgendaQueries queries, CancellationToken cancellationToken)
    {
        var starts = await queries.GetAvailabilityAsync(barberId, serviceId, date, cancellationToken);
        return TypedResults.Ok(new AvailabilityResponse(starts
            .Select(AgendaLocalTime.Format)
            .ToArray()));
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
                    AgendaLocalTime.Format(receipt.StartLocal),
                    AgendaLocalTime.Format(receipt.EndLocal))),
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
        DateOnly date, HttpContext httpContext, AgendaQueries queries, UserManager<BarberAccount> users,
        CancellationToken cancellationToken)
    {
        if (!TryGetBarberId(httpContext, users, out var barberId))
        {
            return TypedResults.Unauthorized();
        }
        if (date == DateOnly.MaxValue)
        {
            return TypedResults.BadRequest(new ApiErrorResponse("invalid_date"));
        }

        var items = await queries.GetOwnAgendaAsync(barberId, date, cancellationToken);
        return TypedResults.Ok<IReadOnlyList<OwnAgendaItemResponse>>(items
            .Select(item => new OwnAgendaItemResponse(item.Id, item.Kind.ToString(), item.StartUtc, item.EndUtc,
                item.ServiceName, item.CustomerName, item.WhatsApp, item.ReleasedAtUtc))
            .ToArray());
    }

    private static async Task<IResult> CreateBlockAsync(
        CreateBlockRequest request, HttpContext httpContext, CreateBlock createBlock,
        UserManager<BarberAccount> users, CancellationToken cancellationToken)
    {
        if (!TryGetBarberId(httpContext, users, out var barberId))
        {
            return TypedResults.Unauthorized();
        }

        var result = await createBlock.ExecuteAsync(barberId, request.StartLocal, request.EndLocal, cancellationToken);
        return result switch
        {
            { Status: BlockStatus.Created, Receipt: { } receipt } =>
                TypedResults.Created($"/api/agenda/me/blocks/{receipt.Id}", new BlockResponse(receipt.Id, receipt.StartUtc, receipt.EndUtc)),
            { Status: BlockStatus.InvalidInterval } => InvalidInterval("Informe um período futuro válido, alinhado a intervalos de 30 minutos."),
            { Status: BlockStatus.InvalidLocalTime } => InvalidInterval("O período contém um horário local inválido."),
            { Status: BlockStatus.Conflict } => TypedResults.Conflict(new ApiErrorResponse("slot_unavailable")),
            _ => throw new InvalidOperationException("Unexpected block result.")
        };

        static IResult InvalidInterval(string message) =>
            TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["interval"] = [message] });
    }

    private static async Task<IResult> DeleteBlockAsync(
        Guid id, HttpContext httpContext, ReleaseAgendaOccupancy releaseOccupancy, UserManager<BarberAccount> users,
        CancellationToken cancellationToken)
    {
        if (!TryGetBarberId(httpContext, users, out var barberId))
        {
            return TypedResults.Unauthorized();
        }

        return await releaseOccupancy.RemoveBlockAsync(barberId, id, cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();
    }

    private static async Task<IResult> CancelBookingAsync(
        Guid id, HttpContext httpContext, ReleaseAgendaOccupancy releaseOccupancy, UserManager<BarberAccount> users,
        CancellationToken cancellationToken)
    {
        if (!TryGetBarberId(httpContext, users, out var barberId))
        {
            return TypedResults.Unauthorized();
        }

        return await releaseOccupancy.CancelBookingAsync(barberId, id, cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();
    }

    private static bool TryGetBarberId(HttpContext context, UserManager<BarberAccount> users, out Guid barberId) =>
        Guid.TryParse(users.GetUserId(context.User), out barberId);
}
