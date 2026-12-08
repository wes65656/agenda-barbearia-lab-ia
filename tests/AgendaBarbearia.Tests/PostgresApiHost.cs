using AgendaBarbearia.Acesso;
using AgendaBarbearia.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Npgsql;
using System.Net.Http.Json;
using System.Text.Json;

namespace AgendaBarbearia.Tests;

internal sealed class PostgresApiHost : IAsyncDisposable
{
    private static readonly SemaphoreSlim MigrationLock = new(1, 1);
    private readonly string _schema;
    private readonly string _adminConnectionString;

    private PostgresApiHost(WebApplicationFactory<Program> factory, string schema, string adminConnectionString)
    {
        Factory = factory;
        _schema = schema;
        _adminConnectionString = adminConnectionString;
        Client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
    }

    public WebApplicationFactory<Program> Factory { get; }

    public HttpClient Client { get; }

    public static async Task<PostgresApiHost> StartAsync(string? targetMigration = null)
    {
        var baseConnectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Default")
            ?? "Host=localhost;Port=5432;Database=agenda_barbearia;Username=agenda_barbearia;Password=local_dev_only";
        var schema = $"test_{Guid.NewGuid():N}";
        var adminConnectionString = new NpgsqlConnectionStringBuilder(baseConnectionString).ConnectionString;

        await using (var adminConnection = new NpgsqlConnection(adminConnectionString))
        {
            await adminConnection.OpenAsync();
            await using var createSchema = new NpgsqlCommand($"CREATE SCHEMA \"{schema}\"", adminConnection);
            await createSchema.ExecuteNonQueryAsync();
        }

        var isolatedConnectionString = new NpgsqlConnectionStringBuilder(baseConnectionString)
        {
            SearchPath = schema
        }.ConnectionString;
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ApplicationDbContext>();
                services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                services.AddDbContext<ApplicationDbContext>(options => options.UseNpgsql(
                    isolatedConnectionString,
                    npgsql => npgsql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.GetName().Name)));
            });
        });
        var host = new PostgresApiHost(factory, schema, adminConnectionString);

        try
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await MigrateAsync(context, targetMigration);
            return host;
        }
        catch
        {
            await host.DisposeAsync();
            throw;
        }
    }

    public static async Task MigrateAsync(ApplicationDbContext context, string? targetMigration = null)
    {
        await MigrationLock.WaitAsync();
        try
        {
            await context.Database.MigrateAsync(targetMigration);
        }
        finally
        {
            MigrationLock.Release();
        }
    }

    public async Task<BarberAccount> CreateAccountAsync(string displayName, string email, string role, bool isBookable = true)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        if (!await roleManager.RoleExistsAsync(role))
        {
            var roleResult = await roleManager.CreateAsync(new IdentityRole<Guid>(role));
            Assert.True(roleResult.Succeeded);
        }

        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<BarberAccount>>();
        var account = new BarberAccount
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            DisplayName = displayName,
            IsBookable = isBookable
        };
        var createResult = await userManager.CreateAsync(account, "Barber!Pass2026");
        Assert.True(createResult.Succeeded, string.Join("; ", createResult.Errors.Select(error => error.Description)));
        var assignmentResult = await userManager.AddToRoleAsync(account, role);
        Assert.True(assignmentResult.Succeeded);
        return account;
    }

    public async Task<string> GetAntiforgeryRequestTokenAsync()
    {
        using var response = await Client.GetAsync("/api/auth/antiforgery");
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("requestToken").GetString()!;
    }

    public async Task<HttpResponseMessage> LoginAsync(string email, string password, string? requestToken = null)
    {
        requestToken ??= await GetAntiforgeryRequestTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { email, password })
        };
        request.Headers.Add("X-CSRF-TOKEN", requestToken);
        return await Client.SendAsync(request);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await Factory.DisposeAsync();

        await using var cleanupConnection = new NpgsqlConnection(_adminConnectionString);
        await cleanupConnection.OpenAsync();
        await using var dropSchema = new NpgsqlCommand($"DROP SCHEMA IF EXISTS \"{_schema}\" CASCADE", cleanupConnection);
        await dropSchema.ExecuteNonQueryAsync();
    }
}
