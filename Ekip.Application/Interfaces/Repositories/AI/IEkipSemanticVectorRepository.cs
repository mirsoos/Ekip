using Ekip.Domain.Entities.AI;

namespace Ekip.Application.Interfaces.Repositories.AI;

public interface IEkipSemanticVectorRepository
{
    void Add(EkipSemanticVector vector);

    Task<EkipSemanticVector?> GetByEkipIdAsync(Guid ekipId, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(Guid ekipId, CancellationToken cancellationToken = default);
}