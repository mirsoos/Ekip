using Ekip.Application.Interfaces.Repositories.Discount;
using Ekip.Domain.Entities.Discount;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Persistence.Repositories.Discount;

internal sealed class PromoCodeRepository(EkipDbContext dbContext) : IPromoCodeRepository
{
    public void Add(PromoCode promoCode)
    {
        dbContext.Set<PromoCode>().Add(promoCode);
    }

    public Task<PromoCode?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<PromoCode>()
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
    }

    public Task<PromoCode?> GetByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        var normalized = code.Trim().ToUpperInvariant();
        return dbContext.Set<PromoCode>()
            .FirstOrDefaultAsync(p => p.Code == normalized, cancellationToken);
    }

    public Task<bool> ExistsByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        var normalized = code.Trim().ToUpperInvariant();
        return dbContext.Set<PromoCode>()
            .AsNoTracking()
            .AnyAsync(p => p.Code == normalized, cancellationToken);
    }

    public async Task<bool> TryConsumeAtomicallyAsync(
        Guid promoCodeId,
        Guid userId,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        var affectedRows = await dbContext.Set<PromoCode>()
            .Where(p => p.Id == promoCodeId &&
                        p.IsActive &&
                        p.UsedCount < p.MaxUses &&
                        p.ExpiresAtUtc > utcNow &&
                        (p.TargetUserId == null || p.TargetUserId == userId))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(p => p.UsedCount, p => p.UsedCount + 1)
                .SetProperty(p => p.UpdatedAtUtc, utcNow),
                cancellationToken);

        return affectedRows == 1;
    }

    public async Task<bool> ReleaseAtomicallyAsync(
        Guid promoCodeId,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        var affectedRows = await dbContext.Set<PromoCode>()
            .Where(p => p.Id == promoCodeId && p.UsedCount > 0)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(p => p.UsedCount, p => p.UsedCount - 1)
                .SetProperty(p => p.UpdatedAtUtc, utcNow),
                cancellationToken);

        return affectedRows == 1;
    }
}