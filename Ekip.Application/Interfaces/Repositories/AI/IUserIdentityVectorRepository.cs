using Ekip.Domain.Entities.AI;

namespace Ekip.Application.Interfaces.Repositories.AI;

public interface IUserIdentityVectorRepository
{
    Task<UserIdentityVector?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<UserIdentityVector?> GetForUpdateAsync(Guid userId, CancellationToken cancellationToken = default);

    void Add(UserIdentityVector vector);
}