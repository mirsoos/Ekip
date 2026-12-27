using Ekip.Domain.Entities.User;

namespace Ekip.Application.Interfaces.Repositories.User;

public interface IFaceVerificationRepository
{
    void Add(FaceVerificationAttempt attempt);

    Task<FaceVerificationAttempt?> GetForUpdateAsync(
        Guid attemptId,
        CancellationToken cancellationToken = default);

    Task<bool> HasPendingAttemptAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}