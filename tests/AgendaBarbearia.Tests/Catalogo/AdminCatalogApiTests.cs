using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace AgendaBarbearia.Tests.Catalogo;

public sealed class AdminCatalogApiTests
{
    [Fact]
    public async Task CatalogManagement_RejectsAnonymousAndRegularBarber()
    {
        await using var host = await PostgresApiHost.StartAsync();

        var anonymous = await host.Client.GetAsync("/api/admin/catalog/services");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        await host.CreateAccountAsync("João", "joao@example.test", "Barber");
        using var login = await host.LoginAsync("joao@example.test", "Barber!Pass2026");
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var barber = await host.Client.GetAsync("/api/admin/catalog/services");
        Assert.Equal(HttpStatusCode.Forbidden, barber.StatusCode);
    }

    [Fact]
    public async Task ShopAdminCanCreateUpdateAndDeactivateServices()
    {
        await using var host = await PostgresApiHost.StartAsync();
        await host.CreateAccountAsync("Dono", "dono@example.test", "ShopAdmin");
        using var login = await host.LoginAsync("dono@example.test", "Barber!Pass2026");
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var antiForgeryToken = await host.GetAntiforgeryRequestTokenAsync();

        using var create = new HttpRequestMessage(HttpMethod.Post, "/api/admin/catalog/services")
        {
            Content = JsonContent.Create(new
            {
                name = "Degradê",
                description = "Corte personalizado",
                durationMinutes = 30,
                priceInCents = 3500,
                displayOrder = 3,
                isActive = true
            })
        };
        create.Headers.Add("X-CSRF-TOKEN", antiForgeryToken);
        using var created = await host.Client.SendAsync(create);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var serviceId = createdJson.RootElement.GetProperty("id").GetGuid();
        Assert.Equal(3500, createdJson.RootElement.GetProperty("priceInCents").GetInt32());

        var updateToken = await host.GetAntiforgeryRequestTokenAsync();
        using var update = new HttpRequestMessage(HttpMethod.Put, $"/api/admin/catalog/services/{serviceId}")
        {
            Content = JsonContent.Create(new
            {
                name = "Degradê premium",
                description = "Corte personalizado",
                durationMinutes = 60,
                priceInCents = 4500,
                displayOrder = 3,
                isActive = false
            })
        };
        update.Headers.Add("X-CSRF-TOKEN", updateToken);
        using var updated = await host.Client.SendAsync(update);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        var publicServices = await host.Client.GetFromJsonAsync<JsonElement[]>("/api/catalog/services");
        Assert.DoesNotContain(publicServices!, service => service.GetProperty("id").GetGuid() == serviceId);

        var allServices = await host.Client.GetFromJsonAsync<JsonElement[]>("/api/admin/catalog/services");
        var disabled = Assert.Single(allServices!, service => service.GetProperty("id").GetGuid() == serviceId);
        Assert.False(disabled.GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task CatalogMutationRejectsMissingAntiforgeryToken()
    {
        await using var host = await PostgresApiHost.StartAsync();
        await host.CreateAccountAsync("Dono", "dono@example.test", "ShopAdmin");
        using var login = await host.LoginAsync("dono@example.test", "Barber!Pass2026");
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var response = await host.Client.PostAsJsonAsync("/api/admin/catalog/services", new
        {
            name = "Corte",
            description = (string?)null,
            durationMinutes = 30,
            priceInCents = (int?)null,
            displayOrder = 0,
            isActive = true
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CatalogMutationReturnsValidationErrors()
    {
        await using var host = await PostgresApiHost.StartAsync();
        await host.CreateAccountAsync("Dono", "dono@example.test", "ShopAdmin");
        using var login = await host.LoginAsync("dono@example.test", "Barber!Pass2026");
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = await host.GetAntiforgeryRequestTokenAsync();

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/admin/catalog/services")
        {
            Content = JsonContent.Create(new
            {
                name = " ",
                description = (string?)null,
                durationMinutes = 45,
                priceInCents = -1,
                displayOrder = -1,
                isActive = true
            })
        };
        request.Headers.Add("X-CSRF-TOKEN", token);
        using var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = json.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("name", out _));
        Assert.True(errors.TryGetProperty("durationMinutes", out _));
        Assert.True(errors.TryGetProperty("priceInCents", out _));
        Assert.True(errors.TryGetProperty("displayOrder", out _));
    }
}
