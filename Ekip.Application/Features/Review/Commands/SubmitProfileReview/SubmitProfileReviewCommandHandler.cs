using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Ekip;
using Ekip.Application.Interfaces.Repositories.Review;
using Ekip.Domain.Entities.Review;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Errors.Review;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Review.Commands.SubmitProfileReview;

internal sealed class SubmitProfileReviewCommandHandler(
    IProfileReviewRepository profileReviewRepository,
    IEkipMemberRepository ekipMemberRepository,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<SubmitProfileReviewCommand, Guid>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan ResultCacheTtl = TimeSpan.FromMinutes(10);

    public async Task<Result<Guid>> Handle(
        SubmitProfileReviewCommand request,
        CancellationToken cancellationToken)
    {
        var cacheKey = RedisSchemaKey.SubmitReviewIdempotency(request.AuthorUserId, request.IdempotencyKey);
        var cachedResult = await idempotencyService.GetCachedResultAsync(cacheKey, cancellationToken);
        if (Guid.TryParseExact(cachedResult, "D", out var existingReviewId))
            return existingReviewId;

        var lockKey = RedisSchemaKey.SubmitReviewLock(request.EkipId, request.AuthorUserId, request.TargetUserId);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return ReviewErrors.SubmissionInProgress;

        try
        {
            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            var authorMember = await ekipMemberRepository.GetByEkipAndUserIdAsync(
                request.EkipId,
                request.AuthorUserId,
                cancellationToken);

            if (authorMember is null || authorMember.AttendanceStatus != AttendanceStatus.CheckedIn)
                return ReviewErrors.AuthorNotCheckedIn;

            var targetMember = await ekipMemberRepository.GetByEkipAndUserIdAsync(
                request.EkipId,
                request.TargetUserId,
                cancellationToken);

            if (targetMember is null || targetMember.AttendanceStatus != AttendanceStatus.CheckedIn)
                return ReviewErrors.TargetNotCheckedIn;

            if (await profileReviewRepository.ExistsAsync(
                request.EkipId,
                request.AuthorUserId,
                request.TargetUserId,
                cancellationToken))
            {
                return ReviewErrors.ReviewAlreadyExists;
            }

            var reviewResult = ProfileReview.Submit(
                targetUserId: request.TargetUserId,
                authorUserId: request.AuthorUserId,
                ekipId: request.EkipId,
                score: request.Score,
                commentText: request.CommentText,
                idempotencyKey: request.IdempotencyKey,
                utcNow: utcNow);

            if (reviewResult.IsFailure)
                return reviewResult.Error;

            profileReviewRepository.Add(reviewResult.Value);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            await idempotencyService.SetCachedResultAsync(
                cacheKey,
                reviewResult.Value.Id.ToString("D"),
                ResultCacheTtl,
                cancellationToken);

            return reviewResult.Value.Id;
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }
}