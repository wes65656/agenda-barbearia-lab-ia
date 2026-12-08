using System.Text.Json;
using System.Net;
using AgendaBarbearia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgendaBarbearia.Tests.Catalogo;

public sealed class CatalogApiTests
{
    [Fact]
    public async Task GetServices_ReturnsOnlyActiveServicesWithPriceInCents()
    {
        await using var host = await PostgresApiHost.StartAsync();
        await using (var scope = host.Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            context.CatalogServices.OrderBy(service => service.DisplayOrder).First().Deactivate();
            await context.SaveChangesAsync();
        }

        var response = await host.Client.GetAsync("/api/catalog/services");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(2, json.RootElement.GetArrayLength());
        var first = json.RootElement[0];
        Assert.Equal("Barba", first.GetProperty("name").GetString());
        Assert.Equal(30, first.GetProperty("durationMinutes").GetInt32());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("priceInCents").ValueKind);
    }

    [Fact]
    public async Task GetBarbers_ReturnsOnlyBookableBarberIdentityWithoutPrivateFields()
    {
        await using var host = await PostgresApiHost.StartAsync();
        var bookable = await host.CreateAccountAsync("João", "joao@example.test", "Barber");
        await host.CreateAccountAsync("Inativo", "inativo@example.test", "Barber", isBookable: false);
        await host.CreateAccountAsync("Admin", "admin@example.test", "ShopAdmin");

        var response = await host.Client.GetAsync("/api/catalog/barbers");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var barbers = json.RootElement.EnumerateArray().ToArray();
        var barber = Assert.Single(barbers);
        Assert.Equal(bookable.Id, barber.GetProperty("id").GetGuid());
        Assert.Equal("João", barber.GetProperty("displayName").GetString());
        Assert.False(barber.TryGetProperty("email", out _));
        Assert.False(barber.TryGetProperty("userName", out _));
    }
}
