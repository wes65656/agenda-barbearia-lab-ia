using AgendaBarbearia.Acesso;
using AgendaBarbearia.Catalogo;
using AgendaBarbearia.Agenda;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AgendaBarbearia.Infrastructure.Persistence;

public sealed class ApplicationDbContext(
    DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<BarberAccount, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<CatalogService> CatalogServices => Set<CatalogService>();

    public DbSet<AgendaOccupancy> AgendaOccupancies => Set<AgendaOccupancy>();

    public DbSet<BookingContact> BookingContacts => Set<BookingContact>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(BarberAccount).Assembly);
        builder.ApplyConfigurationsFromAssembly(typeof(CatalogService).Assembly);
        builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}
