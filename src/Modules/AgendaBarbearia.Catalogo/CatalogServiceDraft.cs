namespace AgendaBarbearia.Catalogo;

public sealed record CatalogServiceDraft(
    string? Name,
    string? Description,
    int DurationMinutes,
    int? PriceInCents,
    int DisplayOrder);
