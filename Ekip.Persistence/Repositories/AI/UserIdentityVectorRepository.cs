using Ekip.Application.Interfaces.Repositories.AI;
using Ekip.Domain.Entities.AI;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Persistence.Repositories.AI;

internal sealed class UserIdentityVectorRepository(EkipDbContext dbContext) : IUserIdentityVectorRepository
{
    public async Task<UserIdentityVector?> GetByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
        => await dbContext.UserIdentityVectors
            .FirstOrDefaultAsync(v => v.UserId == userId, cancellationToken);

    public async Task<UserIdentityVector?> GetForUpdateAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM user_identity_vector WHERE user_id = {userId} FOR UPDATE",
            cancellationToken);

        return await dbContext.UserIdentityVectors
            .FirstOrDefaultAsync(v => v.UserId == userId, cancellationToken);
    }

    public void Add(UserIdentityVector vector) => dbContext.UserIdentityVectors.Add(vector);
}