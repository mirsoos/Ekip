using Ekip.Application.Interfaces.Repositories.Media;
using Ekip.Domain.Entities.Media;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Persistence.Repositories.Media;

internal sealed class MediaRepository(EkipDbContext dbContext) : IMediaRepository
{
    public Task<MediaAsset?> GetByIdAsync(
        Guid mediaAssetId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.MediaAssets
            .FirstOrDefaultAsync(m => m.Id == mediaAssetId, cancellationToken);
    }

    public async Task<MediaAsset?> GetByIdForUpdateAsync(
        Guid mediaAssetId,
        CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM media_asset WHERE id = {mediaAssetId} AND is_deleted = FALSE FOR UPDATE",
            cancellationToken);

        return await dbContext.MediaAssets
            .FirstOrDefaultAsync(m => m.Id == mediaAssetId, cancellationToken);
    }

    public Task<MediaAsset?> GetByStorageKeyAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        var normalized = storageKey.Trim();
        return dbContext.MediaAssets
            .FirstOrDefaultAsync(m => m.StorageKey == normalized, cancellationToken);
    }

    public Task<bool> ExistsByStorageKeyAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        var normalized = storageKey.Trim();
        return dbContext.MediaAssets
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(m => m.StorageKey == normalized, cancellationToken);
    }

    public void Add(MediaAsset mediaAsset)
    {
        dbContext.MediaAssets.Add(mediaAsset);
    }
}