using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Ekip;
using Ekip.Application.Interfaces.Repositories.EkipApplication;
using Ekip.Domain.Entities.Ekip;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Errors.EkipApplication;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.EkipApplication.Commands.ApproveEkipApplication;

internal sealed class ApproveEkipApplicationCommandHandler(
    IEkipApplicationRepository ekipApplicationRepository,
    IEkipRepository ekipRepository,
    IEkipMemberRepository ekipMemberRepository,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<ApproveEkipApplicationCommand>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ResultCacheTtl = TimeSpan.FromMinutes(10);

    public async Task<Result> Handle(
        ApproveEkipApplicationCommand request,
        CancellationToken cancellationToken)
    {
        var cacheKey = RedisSchemaKey.ApproveApplicationIdempotency(request.HostUserId, request.IdempotencyKey);
        var cached = await idempotencyService.GetCachedResultAsync(cacheKey, cancellationToken);
        if (cached is not null)
            return Result.Success();

        var lockKey = RedisSchemaKey.ApproveApplicationLock(request.ApplicationId);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return EkipErrors.CreationInProgress;

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync<Result>(async ct =>
            {
                var utcNow = timeProvider.GetUtcNow().UtcDateTime;

                var application = await ekipApplicationRepository.GetByIdAsync(request.ApplicationId, ct);
                if (application is null)
                    return EkipApplicationErrors.ApplicationNotFound;

                var ekip = await ekipRepository.GetForUpdateAsync(application.EkipId, ct);
                if (ekip is null)
                    return EkipErrors.EkipNotFound;

                if (ekip.CreatorId != request.HostUserId)
                    return EkipApplicationErrors.UnauthorizedHostAction;

                if (ekip.LifecycleStatus is EkipLifecycleStatus.Canceled or EkipLifecycleStatus.Completed)
                    return EkipErrors.InvalidLifecycleTransition;

                if (ekip.MaxMembers.HasValue &&
                    ekip.ApprovedMembersCount + application.PartySize > ekip.MaxMembers.Value)
                {
                    return EkipApplicationErrors.CannotApproveCapacityExceeded;
                }

                var approveResult = application.Approve(utcNow);
                if (approveResult.IsFailure)
                    return approveResult.Error;

                var incrementResult = ekip.IncrementApprovedMembers(application.PartySize, utcNow);
                if (incrementResult.IsFailure)
                    return incrementResult.Error;

                var applicantMemberResult = EkipMember.CreateParticipant(
                    ekipId: ekip.Id,
                    userId: application.ApplicantId,
                    applicationId: application.Id,
                    utcNow: utcNow);

                if (applicantMemberResult.IsFailure)
                    return applicantMemberResult.Error;

                ekipMemberRepository.Add(applicantMemberResult.Value);

                foreach (var companion in application.Companions)
                {
                    var companionMemberResult = EkipMember.CreateParticipant(
                        ekipId: ekip.Id,
                        userId: companion.CompanionUserId,
                        applicationId: application.Id,
                        utcNow: utcNow);

                    if (companionMemberResult.IsFailure)
                        return companionMemberResult.Error;

                    ekipMemberRepository.Add(companionMemberResult.Value);
                }

                await unitOfWork.SaveChangesAsync(ct);

                await idempotencyService.SetCachedResultAsync(
                    cacheKey,
                    "APPROVED",
                    ResultCacheTtl,
                    ct);

                return Result.Success();
            }, cancellationToken);
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }
}