using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RestaurantOS.Domain.Entities;

namespace RestaurantOS.Infrastructure.Persistence.Configurations;

public class TipPoolConfiguration : IEntityTypeConfiguration<TipPool>
{
    private static readonly Guid DefaultPoolId = new("0f6d3c2a-8b1e-4f57-9a4c-5e2d7b9f1c30");

    public void Configure(EntityTypeBuilder<TipPool> builder)
    {
        builder.ToTable("TipPools");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.ServicePercent)
            .IsRequired();

        builder.Property(p => p.KitchenPercent)
            .IsRequired();

        builder.Property(p => p.BarPercent)
            .IsRequired();

        builder.HasQueryFilter(p => !p.IsDeleted);

        builder.HasData(new
        {
            Id = DefaultPoolId,
            ServicePercent = TipPool.DefaultServicePercent,
            KitchenPercent = TipPool.DefaultKitchenPercent,
            BarPercent = TipPool.DefaultBarPercent,
            CreatedAt = new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc),
            IsDeleted = false
        });
    }
}
