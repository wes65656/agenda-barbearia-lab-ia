using AgendaBarbearia.Infrastructure;
using AgendaBarbearia.Web.Commands;
using AgendaBarbearia.Web.Endpoints;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();
builder.Services.AddBarbeariaInfrastructure(builder.Configuration);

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
app.UseRouting();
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

app.Run();

public partial class Program;
