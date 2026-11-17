using Ekip.Domain.Entities.User;

namespace Ekip.Application.Interfaces.Repositories.User;

public interface IUserRelationRepository
{
    void Add(UserRelation relation);

    Task<UserRelation?> GetRelationBetweenUsersAsync(
        Guid user1Id,
        Guid user2Id,
        CancellationToken cancellationToken = default);

    Task<bool> IsBlockedAsync(
        Guid user1Id,
        Guid user2Id,
        CancellationToken cancellationToken = default);
}