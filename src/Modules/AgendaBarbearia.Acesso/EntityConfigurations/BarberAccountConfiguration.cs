using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgendaBarbearia.Acesso.EntityConfigurations;

public sealed class BarberAccountConfiguration : IEntityTypeConfiguration<BarberAccount>
{
    public void Configure(EntityTypeBuilder<BarberAccount> builder)
    {
        builder.Property(account => account.DisplayName)
            .HasMaxLength(120)
            .IsRequired();

        builder.Property(account => account.IsBookable)
            .HasDefaultValue(true);
    }
}
