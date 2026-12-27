using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RestaurantOS.Domain.Entities;

namespace RestaurantOS.Infrastructure.Persistence.Configurations;

public class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("OrderItems");

        builder.HasKey(oi => oi.Id);

        builder.Property(oi => oi.Quantity)
            .IsRequired();

        builder.Property(oi => oi.UnitPrice)
            .IsRequired()
            .HasPrecision(10, 2);

        builder.Property(oi => oi.Status)
            .IsRequired();

        builder.Property(oi => oi.Notes)
            .HasMaxLength(500);

        builder.Ignore(oi => oi.UnitTotal);
        builder.Ignore(oi => oi.TotalPrice);
        builder.Ignore(oi => oi.IsSide);

        // In the item's own row, so a query that forgets an Include can't lose a surcharge from the total.
        builder.OwnsMany(oi => oi.Options, options => options.ToJson());
        builder.Navigation(oi => oi.Options)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasOne<OrderItem>()
            .WithMany()
            .HasForeignKey(oi => oi.ParentItemId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(oi => oi.MenuItemName)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(oi => oi.StationName)
            .IsRequired()
            .HasMaxLength(100);

        builder.HasIndex(oi => new { oi.StationId, oi.Status });

        builder.Property(oi => oi.Course)
            .IsRequired();

        builder.Ignore(oi => oi.IsActive);

        builder.Property(oi => oi.VatRate)
            .IsRequired();

        builder.Property(oi => oi.VatPercent)
            .IsRequired()
            .HasPrecision(5, 2);

        builder.Ignore(oi => oi.IsPaid);

        builder.HasOne<Payment>()
            .WithMany()
            .HasForeignKey(oi => oi.PaymentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(oi => oi.MenuItem)
            .WithMany()
            .HasForeignKey(oi => oi.MenuItemId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasQueryFilter(oi => !oi.IsDeleted);
    }
}