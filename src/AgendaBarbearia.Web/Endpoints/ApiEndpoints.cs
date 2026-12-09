using AgendaBarbearia.Web.Features.Acesso;
using AgendaBarbearia.Web.Features.Agenda;
using AgendaBarbearia.Web.Features.Catalogo;

namespace AgendaBarbearia.Web.Endpoints;

internal static class ApiEndpoints
{
    public static void MapBarbeariaApi(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api").AddEndpointFilter<ApiAntiforgeryFilter>();
        api.MapCatalogEndpoints();
        api.MapAccessEndpoints();
        api.MapAdminCatalogEndpoints();
        api.MapAgendaEndpoints();
    }
}
