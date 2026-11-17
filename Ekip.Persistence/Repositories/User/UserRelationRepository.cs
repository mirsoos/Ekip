using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Entities.User;
using Ekip.Domain.Enums.User;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Persistence.Repositories.User;

internal sealed class UserRelationRepository(EkipDbContext dbContext) : IUserRelationRepository
{
    public void Add(UserRelation relation)
    {
        dbContext.Set<UserRelation>().Add(relation);
    }

    public Task<UserRelation?> GetRelationBetweenUsersAsync(
        Guid user1Id,
        Guid user2Id,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Set<UserRelation>()
            .FirstOrDefaultAsync(r =>
                (r.RequesterId == user1Id && r.ReceiverId == user2Id) ||
                (r.RequesterId == user2Id && r.ReceiverId == user1Id),
                cancellationToken);
    }

    public Task<bool> IsBlockedAsync(
        Guid user1Id,
        Guid user2Id,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Set<UserRelation>()
            .AnyAsync(r =>
                r.Status == UserRelationStatus.Blocked &&
                ((r.RequesterId == user1Id && r.ReceiverId == user2Id) ||
                 (r.RequesterId == user2Id && r.ReceiverId == user1Id)),
                cancellationToken);
    }
}