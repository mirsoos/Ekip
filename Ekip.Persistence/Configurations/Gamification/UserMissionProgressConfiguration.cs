using Ekip.Domain.Entities.Gamification;
using Ekip.Domain.Entities.User;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekip.Persistence.Configurations.Gamification;

public sealed class UserMissionProgressConfiguration : IEntityTypeConfiguration<UserMissionProgress>
{
    public void Configure(EntityTypeBuilder<UserMissionProgress> builder)
    {
        builder.ToTable(nameof(UserMissionProgress));

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property<uint>("Version").IsRowVersion();

        builder.Property(x => x.PeriodKey)
            .HasMaxLength(UserMissionProgress.MaxPeriodKeyLength)
            .IsRequired();

        builder.HasOne<UserAccount>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Mission>()
            .WithMany()
            .HasForeignKey(x => x.MissionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.UserId, x.MissionId, x.PeriodKey }).IsUnique();
        builder.HasIndex(x => new { x.UserId, x.IsCompleted, x.IsClaimed });
    }
}
