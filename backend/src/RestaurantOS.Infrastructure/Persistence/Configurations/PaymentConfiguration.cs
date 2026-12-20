using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RestaurantOS.Domain.Entities;

namespace RestaurantOS.Infrastructure.Persistence.Configurations;

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Amount)
            .IsRequired()
            .HasPrecision(10, 2);

        builder.Property(p => p.Tip)
            .IsRequired()
            .HasPrecision(10, 2);

        builder.Property(p => p.AmountTendered)
            .HasPrecision(10, 2);

        builder.Property(p => p.Method)
            .IsRequired();

        builder.Property(p => p.PaidAt)
            .IsRequired();

        // A first and a last name of up to 100 characters each, and the space between them.
        builder.Property(p => p.ReceivedByName)
            .HasMaxLength(201);

        builder.Ignore(p => p.Change);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(p => p.ReceivedByUserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => p.PaidAt);

        builder.HasQueryFilter(p => !p.IsDeleted);
    }
}
