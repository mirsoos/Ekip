using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Media;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Entities.User;
using Ekip.Domain.Enums.Media;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Commands.SubmitFaceVerification;

internal sealed class SubmitFaceVerificationCommandHandler(
    IUserRepository userRepository,
    IMediaRepository mediaRepository,
    IFaceVerificationRepository faceVerificationRepository,
    IFaceVerificationService faceVerificationService,
    IIdempotencyService idempotencyService,
    ICacheService cacheService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<SubmitFaceVerificationCommand, SubmitFaceVerificationResultDto>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(15);

    public async Task<Result<SubmitFaceVerificationResultDto>> Handle(
        SubmitFaceVerificationCommand request,
        CancellationToken cancellationToken)
    {
        var lockKey = RedisSchemaKey.SubmitFaceVerificationLock(request.UserId);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return UserErrors.FaceVerificationPending;

        try
        {
            var cooldownKey = RedisSchemaKey.FaceVerificationCooldown(request.UserId);
            if (faceVerificationService.CooldownSeconds > 0)
            {
                var existingCooldown = await cacheService.GetCounterAsync(cooldownKey, cancellationToken);
                if (existingCooldown is > 0)
                    return UserErrors.FaceVerificationCooldownActive;
            }

            var txResult = await unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                var account = await userRepository.GetAccountByIdForUpdateAsync(request.UserId, ct);
                if (account is null)
                    return Result<SubmitFaceVerificationResultDto>.Failure(UserErrors.UserNotFound);

                if (account.IsFaceVerified)
                    return Result<SubmitFaceVerificationResultDto>.Failure(UserErrors.FaceAlreadyVerified);

                var profile = await userRepository.GetProfileByUserIdAsync(request.UserId, ct);
                if (profile is null)
                    return Result<SubmitFaceVerificationResultDto>.Failure(UserErrors.ProfileNotFound);

                if (!profile.AvatarAssetId.HasValue)
                    return Result<SubmitFaceVerificationResultDto>.Failure(UserErrors.AvatarRequiredForFaceVerification);

                var selfieAsset = await mediaRepository.GetByIdAsync(request.SelfieMediaAssetId, ct);
                if (selfieAsset is null ||
                    selfieAsset.UploaderId != request.UserId ||
                    selfieAsset.UsageContext != MediaUsageContext.FaceVerificationSelfie ||
                    selfieAsset.ModerationStatus != MediaModerationStatus.Approved)
                {
                    return Result<SubmitFaceVerificationResultDto>.Failure(UserErrors.InvalidSelfieMediaAsset);
                }

                if (await faceVerificationRepository.HasPendingAttemptAsync(request.UserId, ct))
                    return Result<SubmitFaceVerificationResultDto>.Failure(UserErrors.FaceVerificationPending);

                var utcNow = timeProvider.GetUtcNow().UtcDateTime;
                var attempt = FaceVerificationAttempt.Create(
                    userId: request.UserId,
                    avatarAssetId: profile.AvatarAssetId.Value,
                    selfieAssetId: selfieAsset.Id,
                    isAvatarReVerification: false,
                    utcNow: utcNow);

                faceVerificationRepository.Add(attempt);
                await unitOfWork.SaveChangesAsync(ct);

                return Result<SubmitFaceVerificationResultDto>.Success(
                    new SubmitFaceVerificationResultDto(attempt.Id, attempt.Status));
            }, cancellationToken);

            if (txResult.IsSuccess && faceVerificationService.CooldownSeconds > 0)
            {
                await cacheService.IncrementAsync(
                    cooldownKey,
                    TimeSpan.FromSeconds(faceVerificationService.CooldownSeconds),
                    CancellationToken.None);
            }

            return txResult;
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }
}