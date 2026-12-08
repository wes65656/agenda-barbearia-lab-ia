using AgendaBarbearia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AgendaBarbearia.Tests.Catalogo;

public sealed class CatalogMigrationTests
{
    [Fact]
    public async Task CatalogMigration_SeedsInitialServicesWithUnconfiguredPrices()
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Default")
            ?? "Host=localhost;Port=5432;Database=agenda_barbearia;Username=agenda_barbearia;Password=local_dev_only";
        var schema = $"test_{Guid.NewGuid():N}";
        var adminConnectionString = new NpgsqlConnectionStringBuilder(connectionString);

        await using (var adminConnection = new NpgsqlConnection(adminConnectionString.ConnectionString))
        {
            await adminConnection.OpenAsync();
            await using var createSchema = new NpgsqlCommand($"CREATE SCHEMA \"{schema}\"", adminConnection);
            await createSchema.ExecuteNonQueryAsync();
        }

        try
        {
            var isolatedConnectionString = new NpgsqlConnectionStringBuilder(connectionString)
            {
                SearchPath = schema
            };
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseNpgsql(isolatedConnectionString.ConnectionString)
                .Options;

            await using var context = new ApplicationDbContext(options);
            await PostgresApiHost.MigrateAsync(context);

            var services = await context.CatalogServices.AsNoTracking()
                .OrderBy(service => service.DisplayOrder)
                .ToListAsync();

            Assert.Collection(
                services,
                service => AssertService(service, "Corte", 30, 0),
                service => AssertService(service, "Barba", 30, 1),
                service => AssertService(service, "Corte + barba", 60, 2));
        }
        finally
        {
            await using var cleanupConnection = new NpgsqlConnection(adminConnectionString.ConnectionString);
            await cleanupConnection.OpenAsync();
            await using var dropSchema = new NpgsqlCommand($"DROP SCHEMA IF EXISTS \"{schema}\" CASCADE", cleanupConnection);
            await dropSchema.ExecuteNonQueryAsync();
        }
    }

    private static void AssertService(
        AgendaBarbearia.Catalogo.CatalogService service,
        string expectedName,
        int expectedDuration,
        int expectedOrder)
    {
        Assert.Equal(expectedName, service.Name);
        Assert.Equal(expectedDuration, service.DurationMinutes);
        Assert.Null(service.PriceInCents);
        Assert.True(service.IsActive);
        Assert.Equal(expectedOrder, service.DisplayOrder);
    }
}
