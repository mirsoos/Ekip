using Ekip.Application.Interfaces.Repositories.Review;
using Ekip.Domain.Entities.Review;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Persistence.Repositories.Review;

internal sealed class ProfileReviewRepository(EkipDbContext dbContext) : IProfileReviewRepository
{
    public void Add(ProfileReview review)
    {
        dbContext.Set<ProfileReview>().Add(review);
    }

    public Task<ProfileReview?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<ProfileReview>()
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
    }

    public Task<bool> ExistsAsync(
        Guid ekipId,
        Guid authorUserId,
        Guid targetUserId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Set<ProfileReview>()
            .AnyAsync(r => r.EkipId == ekipId &&
                           r.AuthorUserId == authorUserId &&
                           r.TargetUserId == targetUserId,
                      cancellationToken);
    }
}