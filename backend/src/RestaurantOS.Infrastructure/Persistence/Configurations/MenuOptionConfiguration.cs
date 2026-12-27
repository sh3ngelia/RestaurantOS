using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RestaurantOS.Domain.Entities;

namespace RestaurantOS.Infrastructure.Persistence.Configurations;

public class MenuOptionConfiguration : IEntityTypeConfiguration<MenuOption>
{
    public void Configure(EntityTypeBuilder<MenuOption> builder)
    {
        builder.ToTable("MenuOptions");

        builder.HasKey(o => o.Id);

        builder.Property(o => o.Name)
            .HasMaxLength(100);

        builder.Property(o => o.Surcharge)
            .IsRequired()
            .HasPrecision(10, 2);

        builder.Ignore(o => o.IsSide);

        builder.HasOne(o => o.Side)
            .WithMany()
            .HasForeignKey(o => o.SideId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasQueryFilter(o => !o.IsDeleted);
    }
}
