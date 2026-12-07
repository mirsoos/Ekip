using Ekip.Domain.Entities.Gamification;
using Ekip.Domain.Enums.Gamification;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekip.Persistence.Configurations.Gamification;

public sealed class MissionConfiguration : IEntityTypeConfiguration<Mission>
{
    internal static readonly Guid DailyCreateEkipId = new("20000000-0000-7000-8000-000000000001");
    internal static readonly Guid WeeklyCompleteEkipId = new("20000000-0000-7000-8000-000000000002");
    internal static readonly Guid OneTimeFaceVerifyId = new("20000000-0000-7000-8000-000000000003");

    private static readonly DateTime SeedCreatedAtUtc = new(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc);

    public void Configure(EntityTypeBuilder<Mission> builder)
    {
        builder.ToTable(nameof(Mission));

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property<uint>("Version").IsRowVersion();

        builder.Property(x => x.Code)
            .HasMaxLength(Mission.MaxCodeLength)
            .IsRequired();

        builder.Property(x => x.Title)
            .HasMaxLength(Mission.MaxTitleLength)
            .IsRequired();

        builder.Property(x => x.Description)
            .HasMaxLength(Mission.MaxDescriptionLength)
            .IsRequired();

        builder.HasOne<Badge>()
            .WithMany()
            .HasForeignKey(x => x.RewardBadgeId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(x => x.Code).IsUnique();
        builder.HasIndex(x => new { x.IsActive, x.SortOrder });
        builder.HasIndex(x => new { x.IsActive, x.TriggerEventType });

        builder.HasData(
            new
            {
                Id = DailyCreateEkipId,
                Code = "daily_create_ekip",
                Title = "Daily Host",
                Description = "Create an Ekip today.",
                Recurrence = MissionRecurrence.Daily,
                TriggerEventType = ReputationEventType.EkipCreated,
                TargetCount = 1,
                RewardXp = 25,
                RewardHonor = 10,
                RewardBadgeId = (Guid?)null,
                SortOrder = 1,
                IsActive = true,
                CreatedAtUtc = SeedCreatedAtUtc
            },
            new
            {
                Id = WeeklyCompleteEkipId,
                Code = "weekly_complete_ekip",
                Title = "Weekend Gatherer",
                Description = "Complete 2 Ekips this week.",
                Recurrence = MissionRecurrence.Weekly,
                TriggerEventType = ReputationEventType.EkipCompleted,
                TargetCount = 2,
                RewardXp = 100,
                RewardHonor = 40,
                RewardBadgeId = (Guid?)null,
                SortOrder = 2,
                IsActive = true,
                CreatedAtUtc = SeedCreatedAtUtc
            },
            new
            {
                Id = OneTimeFaceVerifyId,
                Code = "onetime_face_verify",
                Title = "Verify Your Identity",
                Description = "Complete face verification to earn a trusted badge.",
                Recurrence = MissionRecurrence.OneTime,
                TriggerEventType = ReputationEventType.FaceVerified,
                TargetCount = 1,
                RewardXp = 50,
                RewardHonor = 25,
                RewardBadgeId = (Guid?)BadgeConfiguration.VerifiedMemberId,
                SortOrder = 3,
                IsActive = true,
                CreatedAtUtc = SeedCreatedAtUtc
            });
    }
}
