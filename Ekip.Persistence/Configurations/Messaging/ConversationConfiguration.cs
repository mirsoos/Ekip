using Ekip.Domain.Entities.Messaging;
using Ekip.Domain.Entities.User;
using Ekip.Domain.ValueObjects.Messaging;
using Ekip.Persistence.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekip.Persistence.Configurations.Messaging;

public sealed class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(EntityTypeBuilder<Conversation> builder)
    {
        builder.ToTable(nameof(Conversation));

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property<uint>("Version").IsRowVersion();

        builder.Property(x => x.ConversationType)
            .IsRequired();

        builder.Property(x => x.LastMessagePreview)
            .HasMaxLength(Conversation.MaxPreviewLength);

        builder.Property(x => x.Theme)
            .HasJsonbConversion<ChatTheme>();

        builder.HasOne<Domain.Entities.Ekip.Ekip>()
            .WithOne()
            .HasForeignKey<Conversation>(x => x.EkipId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<UserAccount>()
            .WithMany()
            .HasForeignKey(x => x.ParticipantOneId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<UserAccount>()
            .WithMany()
            .HasForeignKey(x => x.ParticipantTwoId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.EkipId)
            .IsUnique()
            .HasFilter("ekip_id IS NOT NULL AND is_deleted = false");

        builder.HasIndex(x => new { x.ParticipantOneId, x.ParticipantTwoId })
            .IsUnique()
            .HasFilter("participant_one_id IS NOT NULL AND participant_two_id IS NOT NULL AND is_deleted = false");

        builder.HasIndex(x => x.LastMessageAtUtc)
            .HasFilter("is_deleted = false");

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}