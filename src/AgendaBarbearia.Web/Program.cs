using AgendaBarbearia.Infrastructure;
using AgendaBarbearia.Web.Endpoints;
using AgendaBarbearia.Web.Features.Acesso;
using AgendaBarbearia.Web.Features.Agenda;
using AgendaBarbearia.Web.Features.Catalogo;
using AgendaBarbearia.Web.OpenApi;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();
builder.Services.AddBarbeariaInfrastructure(builder.Configuration);
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(options =>
    {
        options.SwaggerDoc("v1", new OpenApiInfo { Title = "Agenda Barbearia API", Version = "v1" });
        options.DocInclusionPredicate((_, endpoint) =>
            endpoint.RelativePath?.StartsWith("api/", StringComparison.Ordinal) == true);
        options.OperationFilter<AntiforgeryHeaderOperationFilter>();
    });
}

builder.Services.AddAgenda();

var app = builder.Build();

var accountRole = args.Length == 1
    ? args[0].ToLowerInvariant() switch
    {
        "provision-barber" => AgendaBarbearia.Acesso.AccessRoles.Barber,
        "provision-shop-admin" => AgendaBarbearia.Acesso.AccessRoles.ShopAdmin,
        _ => null
    }
    : null;

if (accountRole is not null)
{
    Environment.ExitCode = await ProvisionBarberCommand.RunAsync(app.Services, accountRole);
    return;
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
if (app.Environment.IsDevelopment())
{
    app.MapSwagger();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("./v1/swagger.json", "Agenda Barbearia API"));
}

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();
var api = app.MapGroup("/api").AddEndpointFilter<ApiAntiforgeryFilter>();
api.MapCatalogEndpoints();
api.MapAccessEndpoints();
api.MapAdminCatalogEndpoints();
api.MapAgendaEndpoints();

app.Run();

public partial class Program;
