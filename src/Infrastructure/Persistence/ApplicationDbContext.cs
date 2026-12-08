using AgendaBarbearia.Acesso;
using AgendaBarbearia.Catalogo;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AgendaBarbearia.Infrastructure.Persistence;

public sealed class ApplicationDbContext(
    DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<BarberAccount, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<CatalogService> CatalogServices => Set<CatalogService>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(BarberAccount).Assembly);
        builder.ApplyConfigurationsFromAssembly(typeof(CatalogService).Assembly);
    }
}
