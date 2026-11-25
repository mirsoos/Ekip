using Ekip.Application.Interfaces.Repositories.Ekip;
using Ekip.Domain.Entities.Ekip;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Persistence.Repositories.Ekip;

internal sealed class SavedEkipRepository(EkipDbContext dbContext) : ISavedEkipRepository
{
    public Task<SavedEkip?> GetByUserAndEkipAsync(
        Guid userId,
        Guid ekipId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.SavedEkips
            .FirstOrDefaultAsync(s => s.UserId == userId && s.EkipId == ekipId, cancellationToken);
    }

    public Task<bool> EkipExistsAsync(
        Guid ekipId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Ekips
            .AsNoTracking()
            .AnyAsync(e => e.Id == ekipId, cancellationToken);
    }

    public void Add(SavedEkip savedEkip)
    {
        dbContext.SavedEkips.Add(savedEkip);
    }

    public Task<int> RemoveAsync(
        Guid userId,
        Guid ekipId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.SavedEkips
            .Where(s => s.UserId == userId && s.EkipId == ekipId)
            .ExecuteDeleteAsync(cancellationToken);
    }
}