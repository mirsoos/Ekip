using Ekip.Domain.Entities.Gamification;
using Ekip.Domain.Enums.Gamification;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekip.Persistence.Configurations.Gamification;

public sealed class BadgeConfiguration : IEntityTypeConfiguration<Badge>
{
    internal static readonly Guid FirstEkipCreatedId = new("10000000-0000-7000-8000-000000000001");
    internal static readonly Guid EkipExplorerId = new("10000000-0000-7000-8000-000000000002");
    internal static readonly Guid VerifiedMemberId = new("10000000-0000-7000-8000-000000000003");
    internal static readonly Guid RisingStarId = new("10000000-0000-7000-8000-000000000004");

    private static readonly DateTime SeedCreatedAtUtc = new(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc);

    public void Configure(EntityTypeBuilder<Badge> builder)
    {
        builder.ToTable(nameof(Badge));

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property<uint>("Version").IsRowVersion();

        builder.Property(x => x.Code)
            .HasMaxLength(Badge.MaxCodeLength)
            .IsRequired();

        builder.Property(x => x.Title)
            .HasMaxLength(Badge.MaxTitleLength)
            .IsRequired();

        builder.Property(x => x.Description)
            .HasMaxLength(Badge.MaxDescriptionLength)
            .IsRequired();

        builder.Property(x => x.IconKey)
            .HasMaxLength(Badge.MaxIconKeyLength)
            .IsRequired();

        builder.HasIndex(x => x.Code).IsUnique();
        builder.HasIndex(x => new { x.IsActive, x.SortOrder });

        builder.HasData(
            new
            {
                Id = FirstEkipCreatedId,
                Code = "first_ekip_created",
                Title = "First Spark",
                Description = "Created your very first Ekip.",
                IconKey = "badge_first_ekip",
                ConditionType = BadgeConditionType.ReputationEventCount,
                TriggerEventType = (ReputationEventType?)ReputationEventType.EkipCreated,
                Threshold = 1,
                SortOrder = 1,
                IsActive = true,
                CreatedAtUtc = SeedCreatedAtUtc
            },
            new
            {
                Id = EkipExplorerId,
                Code = "ekip_explorer",
                Title = "Ekip Explorer",
                Description = "Completed 3 Ekips with the community.",
                IconKey = "badge_explorer",
                ConditionType = BadgeConditionType.ReputationEventCount,
                TriggerEventType = (ReputationEventType?)ReputationEventType.EkipCompleted,
                Threshold = 3,
                SortOrder = 2,
                IsActive = true,
                CreatedAtUtc = SeedCreatedAtUtc
            },
            new
            {
                Id = VerifiedMemberId,
                Code = "verified_member",
                Title = "Verified Member",
                Description = "Completed face verification.",
                IconKey = "badge_verified",
                ConditionType = BadgeConditionType.ReputationEventCount,
                TriggerEventType = (ReputationEventType?)ReputationEventType.FaceVerified,
                Threshold = 1,
                SortOrder = 3,
                IsActive = true,
                CreatedAtUtc = SeedCreatedAtUtc
            },
            new
            {
                Id = RisingStarId,
                Code = "rising_star",
                Title = "Rising Star",
                Description = "Reached Level 3.",
                IconKey = "badge_rising_star",
                ConditionType = BadgeConditionType.LevelReached,
                TriggerEventType = (ReputationEventType?)null,
                Threshold = 3,
                SortOrder = 4,
                IsActive = true,
                CreatedAtUtc = SeedCreatedAtUtc
            });
    }
}
