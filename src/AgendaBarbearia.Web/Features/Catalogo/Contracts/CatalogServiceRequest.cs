using AgendaBarbearia.Catalogo;

namespace AgendaBarbearia.Web.Features.Catalogo;

public sealed record CatalogServiceRequest(
    string? Name,
    string? Description,
    int DurationMinutes,
    int? PriceInCents,
    int DisplayOrder,
    bool IsActive = true)
{
    public CatalogServiceDraft ToDraft() =>
        new(Name, Description, DurationMinutes, PriceInCents, DisplayOrder);
}
