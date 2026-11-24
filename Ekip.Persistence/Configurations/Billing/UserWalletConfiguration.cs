using Ekip.Domain.Entities.Billing;
using Ekip.Domain.Entities.User;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ekip.Persistence.Configurations.Billing;

public sealed class UserWalletConfiguration : IEntityTypeConfiguration<UserWallet>
{
    public void Configure(EntityTypeBuilder<UserWallet> builder)
    {
        builder.ToTable(nameof(UserWallet));

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property<uint>("Version").IsRowVersion();

        builder.Ignore(x => x.AvailableBalance);

        builder.Property(x => x.Currency)
            .IsRequired()
            .HasMaxLength(10);

        builder.Property(x => x.Label)
            .HasMaxLength(60);

        builder.Property(x => x.Balance)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(x => x.LockedBalance)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.HasOne<UserAccount>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // One wallet per currency per user
        builder.HasIndex(x => new { x.UserId, x.Currency }).IsUnique();

        // At most one default wallet per user enforced at DB level
        builder.HasIndex(x => x.UserId)
            .IsUnique()
            .HasFilter("is_default = true");

        builder.HasIndex(x => new { x.UserId, x.IsActive });
    }
}