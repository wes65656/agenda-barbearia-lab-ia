namespace AgendaBarbearia.Web.Features.Agenda;

public sealed record AvailabilityResponse(IReadOnlyList<string> StartsLocal);
public sealed record CreateBookingRequest(Guid BarberId, Guid ServiceId, string? StartLocal, string? CustomerName, string? WhatsApp);
public sealed record BookingCreatedResponse(Guid Id, string BarberName, string ServiceName, string StartLocal, string EndLocal);
public sealed record CreateBlockRequest(string? StartLocal, string? EndLocal);
public sealed record BlockResponse(Guid Id, DateTimeOffset StartUtc, DateTimeOffset EndUtc);
public sealed record OwnAgendaItemResponse(Guid Id, string Kind, DateTimeOffset StartUtc, DateTimeOffset EndUtc,
    string? ServiceName, string? CustomerName, string? WhatsApp, DateTimeOffset? ReleasedAtUtc);
