namespace AgendaBarbearia.Web.Features.Catalogo;

public sealed record CatalogServiceResponse(
    Guid Id,
    string Name,
    string? Description,
    int DurationMinutes,
    int? PriceInCents,
    int DisplayOrder);
