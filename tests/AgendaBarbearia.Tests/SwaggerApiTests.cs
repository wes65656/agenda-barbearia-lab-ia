using System.Net;
using System.Text.Json;

namespace AgendaBarbearia.Tests;

public sealed class SwaggerApiTests
{
    [Fact]
    public async Task Swagger_lists_api_routes_and_documents_the_antiforgery_header()
    {
        await using var host = await PostgresApiHost.StartAsync();

        using var ui = await host.Client.GetAsync("/swagger/index.html");
        Assert.Equal(HttpStatusCode.OK, ui.StatusCode);

        using var response = await host.Client.GetAsync("/swagger/v1/swagger.json");
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var paths = json.RootElement.GetProperty("paths");
        Assert.True(paths.GetProperty("/api/catalog/services").TryGetProperty("get", out _));
        Assert.True(paths.GetProperty("/api/auth/antiforgery").TryGetProperty("get", out _));

        foreach (var (path, method) in new[]
        {
            ("/api/auth/login", "post"),
            ("/api/agenda/bookings", "post"),
            ("/api/agenda/me/blocks/{id}", "delete")
        })
        {
            var parameters = paths.GetProperty(path).GetProperty(method).GetProperty("parameters");
            Assert.Contains(parameters.EnumerateArray(), parameter =>
                parameter.GetProperty("in").GetString() == "header" &&
                parameter.GetProperty("name").GetString() == "X-CSRF-TOKEN" &&
                parameter.GetProperty("required").GetBoolean());
        }
    }
}
