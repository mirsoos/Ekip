using Ekip.Application.Interfaces.Repositories.Ekip;
using Ekip.Domain.Entities.Ekip;
using Ekip.Domain.Enums.Ekip;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Persistence.Repositories.Ekip;

internal sealed class EkipMemberRepository(EkipDbContext dbContext) : IEkipMemberRepository
{
    public void Add(EkipMember member)
    {
        dbContext.Set<EkipMember>().Add(member);
    }

    public Task<EkipMember?> GetByEkipAndUserIdAsync(Guid ekipId, Guid userId, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<EkipMember>()
            .FirstOrDefaultAsync(m => m.EkipId == ekipId && m.UserId == userId, cancellationToken);
    }

    public Task<bool> IsUserActiveMemberAsync(Guid ekipId, Guid userId, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<EkipMember>()
            .AnyAsync(m => m.EkipId == ekipId &&
                           m.UserId == userId &&
                           m.MembershipStatus == EkipMembershipStatus.Active,
                      cancellationToken);
    }
}