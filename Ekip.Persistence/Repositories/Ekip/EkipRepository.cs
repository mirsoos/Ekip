using Ekip.Application.Interfaces.Repositories.Ekip;
using Ekip.Domain.Entities.Location;
using Ekip.Domain.Enums.Ekip;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Persistence.Repositories.Ekip;

internal sealed class EkipRepository(EkipDbContext dbContext) : IEkipRepository
{
    public void Add(Domain.Entities.Ekip.Ekip ekip)
    {
        dbContext.Set<Domain.Entities.Ekip.Ekip>().Add(ekip);
    }

    public Task<Domain.Entities.Ekip.Ekip?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<Domain.Entities.Ekip.Ekip>()
            .Include(e => e.HostCompanions)
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
    }

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<Domain.Entities.Ekip.Ekip>()
            .AnyAsync(e => e.Id == id, cancellationToken);
    }

    public Task<int> CountActiveByCreatorIdAsync(Guid creatorId, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<Domain.Entities.Ekip.Ekip>()
            .CountAsync(e => e.CreatorId == creatorId &&
                             (e.LifecycleStatus == EkipLifecycleStatus.Published ||
                              e.LifecycleStatus == EkipLifecycleStatus.WaitingHostCompanions ||
                              e.LifecycleStatus == EkipLifecycleStatus.Full),
                        cancellationToken);
    }

    public Task<bool> ExistsByIdempotencyKeyAsync(Guid idempotencyKey, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<Domain.Entities.Ekip.Ekip>().AsNoTracking()
            .AnyAsync(e => e.IdempotencyKey == idempotencyKey, cancellationToken);
    }

    public Task<bool> CityExistsAndActiveAsync(Guid cityId, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<City>()
            .AnyAsync(c => c.Id == cityId && c.IsActive, cancellationToken);
    }
    public async Task<Domain.Entities.Ekip.Ekip?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM ekip WHERE id = {id} FOR UPDATE",
            cancellationToken);

        return await dbContext.Set<Domain.Entities.Ekip.Ekip>()
            .Include(e => e.HostCompanions)
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
    }
}