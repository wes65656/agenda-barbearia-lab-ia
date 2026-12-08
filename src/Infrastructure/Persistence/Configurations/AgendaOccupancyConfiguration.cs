using AgendaBarbearia.Acesso;
using AgendaBarbearia.Agenda;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgendaBarbearia.Infrastructure.Persistence.Configurations;

public sealed class AgendaOccupancyConfiguration : IEntityTypeConfiguration<AgendaOccupancy>
{
    public void Configure(EntityTypeBuilder<AgendaOccupancy> builder)
    {
        builder.ToTable("AgendaOccupancies", table =>
        {
            table.HasCheckConstraint("CK_AgendaOccupancies_Interval", "\"EndUtc\" > \"StartUtc\"");
            table.HasCheckConstraint("CK_AgendaOccupancies_Kind", "\"Kind\" IN ('Booking', 'Block')");
            table.HasCheckConstraint("CK_AgendaOccupancies_KindFields", "(\"Kind\" = 'Booking' AND \"ServiceId\" IS NOT NULL AND \"ServiceName\" IS NOT NULL AND \"ServiceDurationMinutes\" IS NOT NULL AND \"ServiceDurationMinutes\" > 0 AND (\"ServicePriceInCents\" IS NULL OR \"ServicePriceInCents\" >= 0)) OR (\"Kind\" = 'Block' AND \"ServiceId\" IS NULL AND \"ServiceName\" IS NULL AND \"ServiceDurationMinutes\" IS NULL AND \"ServicePriceInCents\" IS NULL)");
            table.HasCheckConstraint("CK_AgendaOccupancies_ServiceDuration", "\"ServiceDurationMinutes\" IS NULL OR (\"ServiceDurationMinutes\" > 0 AND \"ServiceDurationMinutes\" % 30 = 0)");
            table.HasCheckConstraint("CK_AgendaOccupancies_DurationMatchesInterval", "\"Kind\" <> 'Booking' OR \"EndUtc\" = \"StartUtc\" + (\"ServiceDurationMinutes\" * INTERVAL '1 minute')");
        });

        builder.HasKey(item => item.Id);
        builder.Property(item => item.Kind).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(item => item.ServiceName).HasMaxLength(100);
        builder.HasIndex(item => new { item.BarberId, item.StartUtc });
        builder.HasOne<BarberAccount>().WithMany().HasForeignKey(item => item.BarberId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(item => item.Contact).WithOne(contact => contact.Occupancy).HasForeignKey<BookingContact>(contact => contact.OccupancyId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class BookingContactConfiguration : IEntityTypeConfiguration<BookingContact>
{
    public void Configure(EntityTypeBuilder<BookingContact> builder)
    {
        builder.ToTable("BookingContacts", table =>
        {
            table.HasCheckConstraint("CK_BookingContacts_WhatsAppDigits", "\"WhatsApp\" ~ '^[0-9]{10,13}$'");
        });
        builder.HasKey(contact => contact.OccupancyId);
        builder.Property(contact => contact.CustomerName).HasMaxLength(120).IsRequired();
        builder.Property(contact => contact.WhatsApp).HasMaxLength(13).IsRequired();
        builder.HasIndex(contact => contact.WhatsApp);
    }
}
