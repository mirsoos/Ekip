using Ekip.Domain.Entities.Review;

namespace Ekip.Application.Interfaces.Repositories.Review;

public interface IProfileReviewRepository
{
    void Add(ProfileReview review);

    Task<ProfileReview?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(
        Guid ekipId,
        Guid authorUserId,
        Guid targetUserId,
        CancellationToken cancellationToken = default);
}