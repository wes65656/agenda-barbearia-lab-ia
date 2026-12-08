using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgendaBarbearia.Catalogo.EntityConfigurations;

public sealed class CatalogServiceConfiguration : IEntityTypeConfiguration<CatalogService>
{
    public static readonly Guid HaircutId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    public static readonly Guid BeardId = Guid.Parse("10000000-0000-0000-0000-000000000002");
    public static readonly Guid HaircutAndBeardId = Guid.Parse("10000000-0000-0000-0000-000000000003");

    public void Configure(EntityTypeBuilder<CatalogService> builder)
    {
        builder.ToTable("CatalogServices", table =>
        {
            table.HasCheckConstraint("CK_CatalogServices_DurationMinutes", "\"DurationMinutes\" > 0 AND \"DurationMinutes\" % 30 = 0");
            table.HasCheckConstraint("CK_CatalogServices_PriceInCents", "\"PriceInCents\" IS NULL OR \"PriceInCents\" >= 0");
            table.HasCheckConstraint("CK_CatalogServices_DisplayOrder", "\"DisplayOrder\" >= 0");
        });

        builder.HasKey(service => service.Id);
        builder.Property(service => service.Name).HasMaxLength(100).IsRequired();
        builder.Property(service => service.Description).HasMaxLength(500);
        builder.Property(service => service.DurationMinutes).IsRequired();
        builder.Property(service => service.PriceInCents);
        builder.Property(service => service.IsActive).HasDefaultValue(true).IsRequired();
        builder.Property(service => service.DisplayOrder).IsRequired();
        builder.HasIndex(service => new { service.IsActive, service.DisplayOrder, service.Name });

        builder.HasData(
            CatalogService.Create(new CatalogServiceDraft("Corte", null, 30, null, 0), HaircutId),
            CatalogService.Create(new CatalogServiceDraft("Barba", null, 30, null, 1), BeardId),
            CatalogService.Create(new CatalogServiceDraft("Corte + barba", null, 60, null, 2), HaircutAndBeardId));
    }
}
