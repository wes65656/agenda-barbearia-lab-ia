using AgendaBarbearia.Infrastructure;
using AgendaBarbearia.Web.Commands;
using AgendaBarbearia.Web.Endpoints;
using AgendaBarbearia.Agenda;
using System.Threading.RateLimiting;
using AgendaBarbearia.Web.Services;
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

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<BusinessSchedule>();
builder.Services.AddSingleton<BookingAbuseGuard>();
builder.Services.AddScoped<CreateBooking>();
builder.Services.AddSingleton<BookingContactRetentionService>();
builder.Services.AddHostedService(services => services.GetRequiredService<BookingContactRetentionService>());
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("booking-ip", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(5),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
});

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
