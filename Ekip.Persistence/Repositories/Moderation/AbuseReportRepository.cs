using Ekip.Application.Interfaces.Repositories.Moderation;
using Ekip.Domain.Entities.Moderation;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Persistence.Repositories.Moderation;

internal sealed class AbuseReportRepository(EkipDbContext dbContext) : IAbuseReportRepository
{
    public void Add(AbuseReport report)
    {
        dbContext.Set<AbuseReport>().Add(report);
    }

    public Task<AbuseReport?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<AbuseReport>()
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
    }

    public async Task<AbuseReport?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM abuse_report WHERE id = {id} FOR UPDATE",
            cancellationToken);

        return await dbContext.Set<AbuseReport>()
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
    }

    public Task<Guid?> GetIdByIdempotencyKeyAsync(
        Guid reporterId,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Set<AbuseReport>()
            .AsNoTracking()
            .Where(r => r.ReporterId == reporterId && r.IdempotencyKey == idempotencyKey)
            .Select(r => (Guid?)r.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }
}