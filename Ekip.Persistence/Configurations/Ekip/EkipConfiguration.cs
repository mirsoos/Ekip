using Ekip.Domain.Entities.Location;
using Ekip.Domain.Entities.User;
using Ekip.Persistence.Configurations.Common;
using Ekip.Persistence.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekip.Persistence.Configurations.Ekip;

public sealed class EkipConfiguration : IEntityTypeConfiguration<Domain.Entities.Ekip.Ekip>
{
    public void Configure(EntityTypeBuilder<Domain.Entities.Ekip.Ekip> builder)
    {
        builder.ToTable(nameof(Domain.Entities.Ekip.Ekip));

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property<uint>("Version").IsRowVersion();

        builder.Property(x => x.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(x => x.Description)
            .IsRequired()
            .HasMaxLength(4000);

        builder.Property(x => x.Category)
            .IsRequired();

        builder.Property(x => x.SubCategory)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(x => x.DurationHours)
            .IsRequired();

        // PostGIS Geography Point (SRID 4326)
        builder.Property(x => x.ExactLocationPoint)
            .HasConversion<GeoLocationValueConverter>()
            .HasColumnType("geography(Point, 4326)")
            .IsRequired();

        builder.Property(x => x.PublicMapPoint)
            .HasConversion<GeoLocationValueConverter>()
            .HasColumnType("geography(Point, 4326)")
            .IsRequired();

        builder.Property(x => x.LocationName)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(x => x.AddressDetail)
            .IsRequired()
            .HasMaxLength(1000);

        builder.Property(x => x.HostComposition)
            .IsRequired();

        builder.Property(x => x.EstimatedCost)
            .HasPrecision(18, 2);

        builder.Property(x => x.ModerationStatus)
            .IsRequired();

        builder.Property(x => x.LifecycleStatus)
            .IsRequired();

        builder.Property(x => x.CancellationReason)
            .HasMaxLength(1000);

        builder.Property(x => x.QuorumStatus)
            .IsRequired();

        // PostgreSQL native arrays with Backing Fields
        builder.Property(x => x.Tags)
            .HasField("_tags")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasColumnType("varchar(100)[]");

        builder.Property(x => x.MediaAssetIds)
            .HasField("_mediaAssetIds")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasColumnType("uuid[]");

        builder.Property(x => x.JoinCriteria)
            .HasJsonbConversion()
            .IsRequired();

        // Relationships
        builder.HasOne<UserAccount>()
            .WithMany()
            .HasForeignKey(x => x.CreatorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Domain.Entities.Ekip.RecurringEkip>()
            .WithMany()
            .HasForeignKey(x => x.RecurringEkipId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<City>()
            .WithMany()
            .HasForeignKey(x => x.CityId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.HostCompanions)
            .WithOne()
            .HasForeignKey(x => x.EkipId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(x => x.HostCompanions)
            .HasField("_hostCompanions")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        // Indexes
        builder.HasIndex(x => x.IdempotencyKey).IsUnique();

        // Spatial GIST Index on PublicMapPoint for bounding-box & radius queries
        builder.HasIndex(x => x.PublicMapPoint).HasMethod("gist");

        // GIN Index on Tags array
        builder.HasIndex(x => x.Tags).HasMethod("gin");

        // Composite Index for Main Feed Query
        builder.HasIndex(x => new { x.CityId, x.LifecycleStatus, x.ModerationStatus, x.EventDateTimeUtc });

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}