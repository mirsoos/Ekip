using Ekip.Domain.Entities.Media;

namespace Ekip.Application.Interfaces.Repositories.Media;

public interface IMediaRepository
{
    Task<MediaAsset?> GetByIdAsync(
        Guid mediaAssetId,
        CancellationToken cancellationToken = default);

    Task<MediaAsset?> GetByIdForUpdateAsync(
        Guid mediaAssetId,
        CancellationToken cancellationToken = default);

    Task<MediaAsset?> GetByStorageKeyAsync(
        string storageKey,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsByStorageKeyAsync(
        string storageKey,
        CancellationToken cancellationToken = default);

    void Add(MediaAsset mediaAsset);
}