using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Entities.User;
using Ekip.Domain.Enums.User;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Persistence.Repositories.User;

internal sealed class FaceVerificationRepository(EkipDbContext dbContext) : IFaceVerificationRepository
{
    public void Add(FaceVerificationAttempt attempt)
    {
        dbContext.FaceVerificationAttempts.Add(attempt);
    }

    public async Task<FaceVerificationAttempt?> GetForUpdateAsync(
        Guid attemptId,
        CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM face_verification_attempt WHERE id = {attemptId} FOR UPDATE",
            cancellationToken);

        return await dbContext.FaceVerificationAttempts
            .FirstOrDefaultAsync(a => a.Id == attemptId, cancellationToken);
    }

    public Task<bool> HasPendingAttemptAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.FaceVerificationAttempts
            .AnyAsync(a => a.UserId == userId && a.Status == FaceVerificationStatus.Pending, cancellationToken);
    }
}