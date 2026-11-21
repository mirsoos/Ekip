using Ekip.Domain.Entities.Moderation;

namespace Ekip.Application.Interfaces.Repositories.Moderation;

public interface IAbuseReportRepository
{
    void Add(AbuseReport report);
    Task<AbuseReport?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<AbuseReport?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Guid?> GetIdByIdempotencyKeyAsync(Guid reporterId, Guid idempotencyKey, CancellationToken cancellationToken = default);
}