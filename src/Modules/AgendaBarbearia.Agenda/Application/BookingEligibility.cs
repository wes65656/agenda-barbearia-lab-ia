using AgendaBarbearia.Acesso;
using AgendaBarbearia.Catalogo;
using AgendaBarbearia.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AgendaBarbearia.Agenda.Application;

public sealed class BookingEligibility(ApplicationDbContext context, UserManager<BarberAccount> users)
{
    internal async Task<(BarberAccount Barber, CatalogService Service)?> FindAsync(
        Guid barberId, Guid serviceId, CancellationToken cancellationToken)
    {
        var barber = await users.FindByIdAsync(barberId.ToString());
        var service = await context.CatalogServices.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == serviceId && item.IsActive, cancellationToken);
        if (barber is null || !barber.IsBookable || !await users.IsInRoleAsync(barber, AccessRoles.Barber) || service is null)
        {
            return null;
        }

        return (barber, service);
    }
}
