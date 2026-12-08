using AgendaBarbearia.Acesso;
using AgendaBarbearia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AgendaBarbearia.Tests.Acesso;

public class IdentityMigrationTests
{
    [Fact]
    public async Task IdentityMigrations_CreateTablesAndPersistBarberProfileInPostgres()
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
            Assert.Equal(0, await context.Users.CountAsync());
            Assert.Equal(0, await context.Roles.CountAsync());

            var barber = new BarberAccount
            {
                Id = Guid.NewGuid(),
                UserName = "barbeiro@example.test",
                NormalizedUserName = "BARBEIRO@EXAMPLE.TEST",
                Email = "barbeiro@example.test",
                NormalizedEmail = "BARBEIRO@EXAMPLE.TEST",
                DisplayName = "Barbeiro de Teste"
            };
            context.Users.Add(barber);
            await context.SaveChangesAsync();

            var persistedBarber = await context.Users.AsNoTracking().SingleAsync(user => user.Id == barber.Id);
            Assert.Equal("Barbeiro de Teste", persistedBarber.DisplayName);
            Assert.True(persistedBarber.IsBookable);
        }
        finally
        {
            await using var cleanupConnection = new NpgsqlConnection(adminConnectionString.ConnectionString);
            await cleanupConnection.OpenAsync();
            await using var dropSchema = new NpgsqlCommand($"DROP SCHEMA IF EXISTS \"{schema}\" CASCADE", cleanupConnection);
            await dropSchema.ExecuteNonQueryAsync();
        }
    }
}
