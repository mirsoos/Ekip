using Ekip.Domain.Entities.Ekip;

namespace Ekip.Application.Interfaces.Repositories.Ekip;

public interface ISavedEkipRepository
{
    Task<SavedEkip?> GetByUserAndEkipAsync(
        Guid userId,
        Guid ekipId,
        CancellationToken cancellationToken = default);

    Task<bool> EkipExistsAsync(Guid ekipId, CancellationToken cancellationToken = default);

    void Add(SavedEkip savedEkip);

    Task<int> RemoveAsync(
        Guid userId,
        Guid ekipId,
        CancellationToken cancellationToken = default);
}