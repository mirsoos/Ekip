using Ekip.Domain.Entities.User;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekip.Persistence.Configurations.User;

public sealed class UserRelationConfiguration : IEntityTypeConfiguration<UserRelation>
{
    public void Configure(EntityTypeBuilder<UserRelation> builder)
    {
        builder.ToTable(nameof(UserRelation));

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property<uint>("Version").IsRowVersion();

        builder.Property(x => x.Status)
            .IsRequired();

        builder.Property<Guid>("PairUserA")
            .HasColumnName("pair_user_a")
            .HasComputedColumnSql("LEAST(requester_id, receiver_id)", stored: true);

        builder.Property<Guid>("PairUserB")
            .HasColumnName("pair_user_b")
            .HasComputedColumnSql("GREATEST(requester_id, receiver_id)", stored: true);

        builder.HasOne<UserAccount>()
            .WithMany()
            .HasForeignKey(x => x.RequesterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<UserAccount>()
            .WithMany()
            .HasForeignKey(x => x.ReceiverId)
            .OnDelete(DeleteBehavior.Restrict);

        // Enforce order-independent uniqueness for any pair of users (A,B) == (B,A)
        builder.HasIndex("PairUserA", "PairUserB").IsUnique();

        // Keyset pagination covering indexes for outgoing/incoming lists and accepted friends
        builder.HasIndex(x => new { x.RequesterId, x.Status, x.UpdatedAtUtc, x.Id })
            .IsDescending(false, false, true, true);

        builder.HasIndex(x => new { x.ReceiverId, x.Status, x.UpdatedAtUtc, x.Id })
            .IsDescending(false, false, true, true);
    }
}