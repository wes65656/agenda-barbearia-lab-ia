using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace AgendaBarbearia.Tests.Acesso;

public sealed class AccessApiTests
{
    [Fact]
    public async Task Login_RejectsMissingAntiforgeryToken()
    {
        await using var host = await PostgresApiHost.StartAsync();

        using var response = await host.Client.PostAsJsonAsync("/api/auth/login", new
        {
            email = "barber@example.test",
            password = "Barber!Pass2026"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task BarberCanLoginReadOwnSessionAndLogout()
    {
        await using var host = await PostgresApiHost.StartAsync();
        var barber = await host.CreateAccountAsync("João", "joao@example.test", "Barber");

        using var login = await host.LoginAsync("joao@example.test", "Barber!Pass2026");

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using (var json = JsonDocument.Parse(await login.Content.ReadAsStringAsync()))
        {
            Assert.Equal(barber.Id, json.RootElement.GetProperty("id").GetGuid());
            Assert.Equal("João", json.RootElement.GetProperty("displayName").GetString());
            Assert.Contains("Barber", json.RootElement.GetProperty("roles").EnumerateArray().Select(role => role.GetString()));
            Assert.False(json.RootElement.TryGetProperty("email", out _));
        }

        using var me = await host.Client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        using (var json = JsonDocument.Parse(await me.Content.ReadAsStringAsync()))
        {
            Assert.Equal(barber.Id, json.RootElement.GetProperty("id").GetGuid());
            Assert.False(json.RootElement.TryGetProperty("email", out _));
        }

        var antiForgeryToken = await host.GetAntiforgeryRequestTokenAsync();
        using var logout = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        logout.Headers.Add("X-CSRF-TOKEN", antiForgeryToken);
        using var logoutResponse = await host.Client.SendAsync(logout);
        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);

        using var afterLogout = await host.Client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, afterLogout.StatusCode);
    }

    [Fact]
    public async Task InvalidCredentialsAreGenericAndRepeatedFailuresLockTheAccount()
    {
        await using var host = await PostgresApiHost.StartAsync();
        await host.CreateAccountAsync("João", "joao@example.test", "Barber");
        var antiForgeryToken = await host.GetAntiforgeryRequestTokenAsync();

        using var wrongPassword = await host.LoginAsync("joao@example.test", "Wrong!Password2026", antiForgeryToken);
        using var unknownAccount = await host.LoginAsync("missing@example.test", "Wrong!Password2026", antiForgeryToken);

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownAccount.StatusCode);
        Assert.Equal(await wrongPassword.Content.ReadAsStringAsync(), await unknownAccount.Content.ReadAsStringAsync());

        for (var attempt = 0; attempt < 4; attempt++)
        {
            using var response = await host.LoginAsync("joao@example.test", "Wrong!Password2026", antiForgeryToken);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        using var lockedOut = await host.LoginAsync("joao@example.test", "Barber!Pass2026", antiForgeryToken);
        Assert.Equal(HttpStatusCode.Unauthorized, lockedOut.StatusCode);
    }
}
