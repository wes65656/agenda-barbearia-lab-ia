namespace AgendaBarbearia.Agenda;

public enum OccupancyKind
{
    Booking,
    Block
}

public sealed class AgendaOccupancy
{
    private AgendaOccupancy() { }

    private AgendaOccupancy(Guid barberId, DateTimeOffset startUtc, DateTimeOffset endUtc, OccupancyKind kind)
    {
        Id = Guid.NewGuid();
        BarberId = barberId;
        StartUtc = startUtc.ToUniversalTime();
        EndUtc = endUtc.ToUniversalTime();
        Kind = kind;
    }

    public Guid Id { get; private set; }
    public Guid BarberId { get; private set; }
    public DateTimeOffset StartUtc { get; private set; }
    public DateTimeOffset EndUtc { get; private set; }
    public OccupancyKind Kind { get; private set; }
    public DateTimeOffset? ReleasedAtUtc { get; private set; }
    public Guid? ServiceId { get; private set; }
    public string? ServiceName { get; private set; }
    public int? ServiceDurationMinutes { get; private set; }
    public int? ServicePriceInCents { get; private set; }
    public BookingContact? Contact { get; private set; }

    public static AgendaOccupancy CreateBooking(Guid barberId, DateTimeOffset startUtc, DateTimeOffset endUtc,
        Guid serviceId, string serviceName, int durationMinutes, int? priceInCents, string customerName, string whatsApp)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);
        ArgumentException.ThrowIfNullOrWhiteSpace(customerName);
        ArgumentException.ThrowIfNullOrWhiteSpace(whatsApp);
        var occupancy = new AgendaOccupancy(barberId, startUtc, endUtc, OccupancyKind.Booking)
        {
            ServiceId = serviceId,
            ServiceName = serviceName,
            ServiceDurationMinutes = durationMinutes,
            ServicePriceInCents = priceInCents
        };
        occupancy.Contact = BookingContact.Create(occupancy.Id, customerName.Trim(), whatsApp);
        return occupancy;
    }

    public static AgendaOccupancy CreateBlock(Guid barberId, DateTimeOffset startUtc, DateTimeOffset endUtc) =>
        new(barberId, startUtc, endUtc, OccupancyKind.Block);

    public void Release(DateTimeOffset nowUtc)
    {
        if (ReleasedAtUtc is null)
        {
            ReleasedAtUtc = nowUtc.ToUniversalTime();
        }
    }
}

public sealed class BookingContact
{
    private BookingContact() { }

    private BookingContact(Guid occupancyId, string customerName, string whatsApp)
    {
        OccupancyId = occupancyId;
        CustomerName = customerName;
        WhatsApp = whatsApp;
    }

    public Guid OccupancyId { get; private set; }
    public AgendaOccupancy Occupancy { get; private set; } = null!;
    public string CustomerName { get; private set; } = string.Empty;
    public string WhatsApp { get; private set; } = string.Empty;

    internal static BookingContact Create(Guid occupancyId, string customerName, string whatsApp) =>
        new(occupancyId, customerName, whatsApp);
}
