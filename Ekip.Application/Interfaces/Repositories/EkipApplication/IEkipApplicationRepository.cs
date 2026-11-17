using Ekip.Domain.Entities.EkipApplication;

namespace Ekip.Application.Interfaces.Repositories.EkipApplication;

public interface IEkipApplicationRepository
{
    void Add(Domain.Entities.EkipApplication.EkipApplication application);

    Task<Domain.Entities.EkipApplication.EkipApplication?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> HasActiveApplicationAsync(Guid applicantId, Guid ekipId, CancellationToken cancellationToken = default);

    Task<int> GetWaitlistPositionAsync(Guid ekipId, DateTime createdAtUtc, CancellationToken cancellationToken = default);
}