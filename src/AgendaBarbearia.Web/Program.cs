using AgendaBarbearia.Infrastructure;
using AgendaBarbearia.Web.Endpoints;
using AgendaBarbearia.Web.Features.Acesso;
using AgendaBarbearia.Web.Features.Agenda;
using AgendaBarbearia.Web.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();
builder.Services.AddBarbeariaInfrastructure(builder.Configuration);
builder.Services.AddAccess();

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddBarbeariaSwagger();
}

builder.Services.AddAgenda(builder.Configuration);

var app = builder.Build();

if (await ProvisionBarberCommand.TryRunAsync(app.Services, args) is int exitCode)
{
    Environment.ExitCode = exitCode;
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
    app.MapBarbeariaSwagger();
}

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();
app.MapBarbeariaApi();

app.Run();

public partial class Program;
