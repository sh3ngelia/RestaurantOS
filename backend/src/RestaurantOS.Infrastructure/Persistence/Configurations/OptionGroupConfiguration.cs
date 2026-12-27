using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RestaurantOS.Domain.Entities;

namespace RestaurantOS.Infrastructure.Persistence.Configurations;

public class OptionGroupConfiguration : IEntityTypeConfiguration<OptionGroup>
{
    public void Configure(EntityTypeBuilder<OptionGroup> builder)
    {
        builder.ToTable("OptionGroups");

        builder.HasKey(g => g.Id);

        builder.Property(g => g.Name)
            .IsRequired()
            .HasMaxLength(100);

        builder.HasIndex(g => g.Name)
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false");

        builder.Ignore(g => g.IsRequired);
        builder.Ignore(g => g.IsVariant);

        builder.HasMany(g => g.Options)
            .WithOne()
            .HasForeignKey(o => o.OptionGroupId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(g => g.Options)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(g => g.MenuItems)
            .WithMany(i => i.OptionGroups)
            .UsingEntity(
                "MenuItemOptionGroups",
                right => right.HasOne(typeof(MenuItem)).WithMany().HasForeignKey("MenuItemId"),
                left => left.HasOne(typeof(OptionGroup)).WithMany().HasForeignKey("OptionGroupId"));

        builder.Navigation(g => g.MenuItems)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasQueryFilter(g => !g.IsDeleted);
    }
}
