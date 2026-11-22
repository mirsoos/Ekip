using Ekip.Domain.Entities.AI;
using Ekip.Domain.Entities.User;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekip.Persistence.Configurations.AI;

public sealed class AIConversationConfiguration : IEntityTypeConfiguration<AIConversation>
{
    public void Configure(EntityTypeBuilder<AIConversation> builder)
    {
        builder.ToTable(nameof(AIConversation));

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property<uint>("Version").IsRowVersion();

        builder.Property(x => x.Title)
            .HasMaxLength(AIConversation.MaxTitleLength);

        builder.Property(x => x.ContextMode)
            .IsRequired();

        builder.Property(x => x.LastActivityAtUtc)
            .IsRequired();

        builder.HasOne<UserAccount>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.UserId, x.LastActivityAtUtc, x.Id })
            .HasFilter("is_deleted = false");

        builder.HasIndex(x => x.IsMemoryExtracted)
            .HasFilter("is_memory_extracted = false AND is_deleted = false");

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}