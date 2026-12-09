using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AgendaBarbearia.Tests.Agenda;

public sealed class BookingRenderIngressTests
{
    [Theory]
    [InlineData(false, HttpStatusCode.TooManyRequests)]
    [InlineData(true, HttpStatusCode.BadRequest)]
    public async Task Cloudflare_addresses_separate_quotas_only_on_render_demo(
        bool renderIngress, HttpStatusCode expectedForSecondVisitor)
    {
        await using var host = await PostgresApiHost.StartAsync();
        await using var factory = host.Factory.WithWebHostBuilder(builder =>
            builder.UseSetting("Demo:RenderIngress", renderIngress.ToString()));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        using var tokenResponse = await client.GetAsync("/api/auth/antiforgery");
        tokenResponse.EnsureSuccessStatusCode();
        using var token = JsonDocument.Parse(await tokenResponse.Content.ReadAsStringAsync());
        var requestToken = token.RootElement.GetProperty("requestToken").GetString();

        async Task<HttpStatusCode> SubmitAsync(string playerAddress)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/agenda/bookings")
            {
                Content = JsonContent.Create(new { customerName = "Teste", whatsApp = "0000000000" })
            };
            request.Headers.Add("X-CSRF-TOKEN", requestToken);
            request.Headers.Add("CF-Connecting-IP", playerAddress);
            using var response = await client.SendAsync(request);
            return response.StatusCode;
        }

        for (var attempt = 0; attempt < 10; attempt++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, await SubmitAsync("203.0.113.10"));
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, await SubmitAsync("203.0.113.10"));
        Assert.Equal(expectedForSecondVisitor, await SubmitAsync("203.0.113.20"));
    }
}
