using Ekip.Domain.Entities.Ekip;

namespace Ekip.Application.Interfaces.Repositories.Ekip;

public interface IEkipRepository
{
    void Add(Domain.Entities.Ekip.Ekip ekip);

    Task<Domain.Entities.Ekip.Ekip?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);

    Task<int> CountActiveByCreatorIdAsync(Guid creatorId, CancellationToken cancellationToken = default);
    Task<bool> ExistsByIdempotencyKeyAsync(Guid idempotencyKey, CancellationToken cancellationToken = default);

    Task<bool> CityExistsAndActiveAsync(Guid cityId, CancellationToken cancellationToken = default);
    Task<Domain.Entities.Ekip.Ekip?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default);
}