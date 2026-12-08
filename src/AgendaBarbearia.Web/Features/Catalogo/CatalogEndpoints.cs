using AgendaBarbearia.Acesso;
using AgendaBarbearia.Catalogo;
using AgendaBarbearia.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace AgendaBarbearia.Web.Features.Catalogo;

public static class CatalogEndpoints
{
    public static RouteGroupBuilder MapCatalogEndpoints(this RouteGroupBuilder endpoints)
    {
        var catalog = endpoints.MapGroup("/catalog");
        catalog.MapGet("/services", GetServicesAsync);
        catalog.MapGet("/barbers", GetBarbersAsync);
        return endpoints;
    }

    private static async Task<Ok<IReadOnlyList<CatalogServiceResponse>>> GetServicesAsync(
        ApplicationDbContext context,
        CancellationToken cancellationToken)
    {
        var services = await context.CatalogServices.AsNoTracking()
            .Where(service => service.IsActive)
            .OrderBy(service => service.DisplayOrder)
            .ThenBy(service => service.Name)
            .Select(service => new CatalogServiceResponse(
                service.Id,
                service.Name,
                service.Description,
                service.DurationMinutes,
                service.PriceInCents,
                service.DisplayOrder))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok<IReadOnlyList<CatalogServiceResponse>>(services);
    }

    private static async Task<Ok<IReadOnlyList<BarberSummaryResponse>>> GetBarbersAsync(
        UserManager<BarberAccount> userManager)
    {
        var accounts = await userManager.GetUsersInRoleAsync(AccessRoles.Barber);
        var barbers = accounts
            .Where(account => account.IsBookable)
            .OrderBy(account => account.DisplayName, StringComparer.CurrentCulture)
            .Select(account => new BarberSummaryResponse(account.Id, account.DisplayName))
            .ToArray();

        return TypedResults.Ok<IReadOnlyList<BarberSummaryResponse>>(barbers);
    }

    public sealed record CatalogServiceResponse(
        Guid Id,
        string Name,
        string? Description,
        int DurationMinutes,
        int? PriceInCents,
        int DisplayOrder);

    public sealed record BarberSummaryResponse(Guid Id, string DisplayName);
}
