namespace AgendaBarbearia.Web.Features.Catalogo;

public sealed record AdminCatalogServiceResponse(
    Guid Id,
    string Name,
    string? Description,
    int DurationMinutes,
    int? PriceInCents,
    int DisplayOrder,
    bool IsActive);
