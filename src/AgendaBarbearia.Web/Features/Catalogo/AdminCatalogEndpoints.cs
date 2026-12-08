using System.Linq.Expressions;
using AgendaBarbearia.Acesso;
using AgendaBarbearia.Catalogo;
using AgendaBarbearia.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace AgendaBarbearia.Web.Features.Catalogo;

public static class AdminCatalogEndpoints
{
    public static RouteGroupBuilder MapAdminCatalogEndpoints(this RouteGroupBuilder api)
    {
        var catalog = api.MapGroup("/admin/catalog")
            .RequireAuthorization(policy => policy.RequireRole(AccessRoles.ShopAdmin));
        catalog.MapGet("/services", ListServicesAsync);
        catalog.MapPost("/services", CreateServiceAsync);
        catalog.MapPut("/services/{id:guid}", UpdateServiceAsync);
        return api;
    }

    private static async Task<Ok<IReadOnlyList<AdminCatalogServiceResponse>>> ListServicesAsync(
        ApplicationDbContext context,
        CancellationToken cancellationToken)
    {
        var services = await context.CatalogServices.AsNoTracking()
            .OrderBy(service => service.DisplayOrder)
            .ThenBy(service => service.Name)
            .Select(ToResponse())
            .ToListAsync(cancellationToken);
        return TypedResults.Ok<IReadOnlyList<AdminCatalogServiceResponse>>(services);
    }

    private static async Task<IResult> CreateServiceAsync(
        CatalogServiceRequest request,
        ApplicationDbContext context,
        CancellationToken cancellationToken)
    {
        try
        {
            var service = CatalogService.Create(request.ToDraft());
            if (!request.IsActive)
            {
                service.Deactivate();
            }

            context.CatalogServices.Add(service);
            await context.SaveChangesAsync(cancellationToken);
            var response = ToResponse(service);
            return TypedResults.Created($"/api/admin/catalog/services/{service.Id}", response);
        }
        catch (CatalogServiceValidationException exception)
        {
            return TypedResults.ValidationProblem(exception.Errors);
        }
    }

    private static async Task<IResult> UpdateServiceAsync(
        Guid id,
        CatalogServiceRequest request,
        ApplicationDbContext context,
        CancellationToken cancellationToken)
    {
        var service = await context.CatalogServices.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (service is null)
        {
            return TypedResults.NotFound();
        }

        try
        {
            service.Update(request.ToDraft());
            if (request.IsActive)
            {
                service.Activate();
            }
            else
            {
                service.Deactivate();
            }

            await context.SaveChangesAsync(cancellationToken);
            return TypedResults.Ok(ToResponse(service));
        }
        catch (CatalogServiceValidationException exception)
        {
            return TypedResults.ValidationProblem(exception.Errors);
        }
    }

    private static Expression<Func<CatalogService, AdminCatalogServiceResponse>> ToResponse() =>
        service => new AdminCatalogServiceResponse(
            service.Id,
            service.Name,
            service.Description,
            service.DurationMinutes,
            service.PriceInCents,
            service.DisplayOrder,
            service.IsActive);

    private static AdminCatalogServiceResponse ToResponse(CatalogService service) =>
        new(service.Id, service.Name, service.Description, service.DurationMinutes,
            service.PriceInCents, service.DisplayOrder, service.IsActive);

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

    public sealed record AdminCatalogServiceResponse(
        Guid Id,
        string Name,
        string? Description,
        int DurationMinutes,
        int? PriceInCents,
        int DisplayOrder,
        bool IsActive);
}
