using Ekip.Domain.Entities.User;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekip.Persistence.Configurations.User;

public sealed class FaceVerificationAttemptConfiguration : IEntityTypeConfiguration<FaceVerificationAttempt>
{
    public void Configure(EntityTypeBuilder<FaceVerificationAttempt> builder)
    {
        builder.ToTable(nameof(FaceVerificationAttempt));

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property<uint>("Version").IsRowVersion();

        builder.Property(x => x.SimilarityScore)
            .HasPrecision(5, 4);

        builder.Property(x => x.LivenessScore)
            .HasPrecision(5, 4);

        builder.Property(x => x.FailureReason)
            .HasMaxLength(FaceVerificationAttempt.MaxFailureReasonLength);

        builder.HasOne<UserAccount>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.UserId, x.Id })
            .IsDescending(false, true);

        // Enforce at most one Pending verification attempt per user at DB level
        builder.HasIndex(x => x.UserId)
            .IsUnique()
            .HasFilter("status = 1");
    }
}