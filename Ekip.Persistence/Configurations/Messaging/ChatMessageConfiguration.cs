using Ekip.Domain.Entities.Messaging;
using Ekip.Domain.Entities.User;
using Ekip.Domain.ValueObjects.Messaging;
using Ekip.Persistence.Configurations.Common;
using Ekip.Persistence.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekip.Persistence.Configurations.Messaging;

public sealed class ChatMessageConfiguration : IEntityTypeConfiguration<ChatMessage>
{
    public void Configure(EntityTypeBuilder<ChatMessage> builder)
    {
        builder.ToTable(nameof(ChatMessage));

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property<uint>("Version").IsRowVersion();

        builder.Property(x => x.Type)
            .IsRequired();

        builder.Property(x => x.ContentText)
            .HasMaxLength(ChatMessage.MaxContentLength);

        builder.Property(x => x.Location)
            .HasConversion<GeoLocationValueConverter>()
            .HasColumnType("geography(Point, 4326)");

        builder.Property(x => x.Attachment)
            .HasJsonbConversion<ChatAttachment>();

        builder.HasOne<Conversation>()
            .WithMany()
            .HasForeignKey(x => x.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<UserAccount>()
            .WithMany()
            .HasForeignKey(x => x.SenderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.SenderId, x.IdempotencyKey })
            .IsUnique();

        builder.HasIndex(x => new { x.ConversationId, x.Id })
            .HasFilter("is_deleted = false");

        builder.HasIndex(x => new { x.ConversationId, x.IsPinned })
            .HasFilter("is_pinned = true AND is_deleted = false");

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}