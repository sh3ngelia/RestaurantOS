using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RestaurantOS.Domain.Entities;

namespace RestaurantOS.Infrastructure.Persistence.Configurations;

public class TipDistributionLineConfiguration : IEntityTypeConfiguration<TipDistributionLine>
{
    public void Configure(EntityTypeBuilder<TipDistributionLine> builder)
    {
        builder.ToTable("TipDistributionLines");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.FullName)
            .IsRequired()
            .HasMaxLength(201);

        builder.Property(l => l.Group)
            .IsRequired();

        builder.Property(l => l.Amount)
            .IsRequired()
            .HasPrecision(10, 2);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(l => l.UserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasQueryFilter(l => !l.IsDeleted);
    }
}
