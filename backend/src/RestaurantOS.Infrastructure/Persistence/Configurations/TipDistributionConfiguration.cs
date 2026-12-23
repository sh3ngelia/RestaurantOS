using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RestaurantOS.Domain.Entities;

namespace RestaurantOS.Infrastructure.Persistence.Configurations;

public class TipDistributionConfiguration : IEntityTypeConfiguration<TipDistribution>
{
    public void Configure(EntityTypeBuilder<TipDistribution> builder)
    {
        builder.ToTable("TipDistributions");

        builder.HasKey(d => d.Id);

        // Reopened days leave their old version behind, so only one that still counts is allowed per day.
        builder.HasIndex(d => d.Date)
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false");

        builder.Property(d => d.Total)
            .IsRequired()
            .HasPrecision(10, 2);

        builder.Property(d => d.SavedByName)
            .IsRequired()
            .HasMaxLength(201);

        builder.Ignore(d => d.HasManualEdits);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(d => d.SavedByUserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(d => d.Lines)
            .WithOne()
            .HasForeignKey(l => l.TipDistributionId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasQueryFilter(d => !d.IsDeleted);
    }
}
