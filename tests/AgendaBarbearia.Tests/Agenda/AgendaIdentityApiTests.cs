using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using AgendaBarbearia.Acesso;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AgendaBarbearia.Tests.Agenda;

public sealed class AgendaIdentityApiTests
{
    [Theory]
    [InlineData("GET", "/api/agenda/me?date=2099-01-02")]
    [InlineData("POST", "/api/agenda/me/blocks")]
    [InlineData("DELETE", "/api/agenda/me/blocks/10000000-0000-0000-0000-000000000001")]
    [InlineData("POST", "/api/agenda/me/bookings/10000000-0000-0000-0000-000000000001/cancel")]
    public async Task Private_agenda_routes_reject_an_invalid_barber_id(string method, string path)
    {
        await using var host = await PostgresApiHost.StartAsync();
        await using var factory = host.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services
                .AddAuthentication(options => options.DefaultAuthenticateScheme = InvalidBarberHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, InvalidBarberHandler>(InvalidBarberHandler.SchemeName, _ => { })));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method != "GET")
        {
            using var tokenResponse = await client.GetAsync("/api/auth/antiforgery");
            tokenResponse.EnsureSuccessStatusCode();
            using var token = JsonDocument.Parse(await tokenResponse.Content.ReadAsStringAsync());
            request.Headers.Add("X-CSRF-TOKEN", token.RootElement.GetProperty("requestToken").GetString());
        }

        if (path == "/api/agenda/me/blocks")
        {
            request.Content = JsonContent.Create(new { startLocal = "2099-01-02T09:00", endLocal = "2099-01-02T09:30" });
        }

        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private sealed class InvalidBarberHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string SchemeName = "InvalidBarber";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var identity = new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, "invalid-id"), new Claim(ClaimTypes.Role, AccessRoles.Barber)],
                SchemeName);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
        }
    }
}
