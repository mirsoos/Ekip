using Ekip.Application.Interfaces.Repositories.AI;
using Ekip.Domain.Entities.AI;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Persistence.Repositories.AI;

internal sealed class EkipSemanticVectorRepository(EkipDbContext dbContext) : IEkipSemanticVectorRepository
{
    public void Add(EkipSemanticVector vector)
    {
        dbContext.Set<EkipSemanticVector>().Add(vector);
    }

    public Task<EkipSemanticVector?> GetByEkipIdAsync(Guid ekipId, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<EkipSemanticVector>()
            .FirstOrDefaultAsync(v => v.EkipId == ekipId, cancellationToken);
    }

    public Task<bool> ExistsAsync(Guid ekipId, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<EkipSemanticVector>()
            .AnyAsync(v => v.EkipId == ekipId, cancellationToken);
    }
}