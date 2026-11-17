using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Ekip;
using Ekip.Application.Interfaces.Repositories.EkipApplication;
using Ekip.Application.Interfaces.Repositories.Gamification;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Entities.Ekip;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Enums.EkipApplication;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Errors.EkipApplication;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.EkipApplication.Commands.ApplyToEkip;

internal sealed class ApplyToEkipCommandHandler(
    IEkipRepository ekipRepository,
    IEkipApplicationRepository ekipApplicationRepository,
    IEkipMemberRepository ekipMemberRepository,
    IUserRepository userRepository,
    IGamificationRepository gamificationRepository,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<ApplyToEkipCommand, Guid>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ResultCacheTtl = TimeSpan.FromMinutes(10);

    public async Task<Result<Guid>> Handle(
        ApplyToEkipCommand request,
        CancellationToken cancellationToken)
    {
        var cacheKey = RedisSchemaKey.ApplyEkipIdempotency(request.ApplicantId, request.IdempotencyKey);
        var cachedResult = await idempotencyService.GetCachedResultAsync(cacheKey, cancellationToken);
        if (Guid.TryParseExact(cachedResult, "D", out var existingAppId))
            return existingAppId;

        var lockKey = RedisSchemaKey.ApplyEkipLock(request.ApplicantId, request.EkipId);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return EkipErrors.CreationInProgress;

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync<Result<Guid>>(async ct =>
            {
                var utcNow = timeProvider.GetUtcNow().UtcDateTime;

                var ekip = await ekipRepository.GetForUpdateAsync(request.EkipId, ct);
                if (ekip is null)
                    return EkipErrors.EkipNotFound;

                if (ekip.CreatorId == request.ApplicantId)
                    return EkipApplicationErrors.HostCannotApplyToOwnEkip;

                if (ekip.LifecycleStatus is EkipLifecycleStatus.Canceled
                                         or EkipLifecycleStatus.Completed
                                         or EkipLifecycleStatus.WaitingHostCompanions)
                {
                    return EkipApplicationErrors.EkipNotAcceptingApplications;
                }

                if (utcNow >= ekip.JoinDeadlineUtc)
                    return EkipApplicationErrors.JoinDeadlinePassed;

                if (await ekipMemberRepository.IsUserActiveMemberAsync(ekip.Id, request.ApplicantId, ct))
                    return EkipApplicationErrors.AlreadyActiveMember;

                if (await ekipApplicationRepository.HasActiveApplicationAsync(request.ApplicantId, ekip.Id, ct))
                    return EkipApplicationErrors.AlreadyHasActiveApplication;

                var profile = await userRepository.GetProfileByUserIdAsync(request.ApplicantId, ct);
                if (profile is null)
                    return EkipApplicationErrors.EkipNotAcceptingApplications;

                var summary = await gamificationRepository.GetSummaryByUserIdAsync(request.ApplicantId, ct);

                var evaluationResult = ekip.JoinCriteria.EvaluateApplicant(
                    gender: profile.UserGender,
                    birthDate: profile.BirthDate,
                    level: summary?.CurrentLevel ?? 1,
                    publicScore: summary?.PublicScore ?? 0m,
                    honor: summary?.TotalHonor ?? 0,
                    joinType: request.JoinType,
                    utcNow: utcNow);

                if (evaluationResult.IsFailure)
                    return evaluationResult.Error;

                var isEkipCurrentlyFull = ekip.LifecycleStatus == EkipLifecycleStatus.Full ||
                                          (ekip.MaxMembers.HasValue && ekip.ApprovedMembersCount >= ekip.MaxMembers.Value);

                var applicationResult = Domain.Entities.EkipApplication.EkipApplication.Create(
                    idempotencyKey: request.IdempotencyKey,
                    ekipId: ekip.Id,
                    applicantId: request.ApplicantId,
                    joinType: request.JoinType,
                    introNote: request.IntroNote,
                    utcNow: utcNow,
                    companionUserIds: request.CompanionUserIds,
                    isEkipCurrentlyFull: isEkipCurrentlyFull);

                if (applicationResult.IsFailure)
                    return applicationResult.Error;

                var application = applicationResult.Value;

                if (ekip.JoinCriteria.IsAutoAccept &&
                    !isEkipCurrentlyFull &&
                    application.ApplicationStatus == EkipApplicationStatus.PendingHostApproval)
                {
                    application.Approve(utcNow);
                    ekip.IncrementApprovedMembers(application.PartySize, utcNow);

                    var memberResult = EkipMember.CreateParticipant(
                        ekipId: ekip.Id,
                        userId: request.ApplicantId,
                        applicationId: application.Id,
                        utcNow: utcNow);

                    if (memberResult.IsFailure)
                        return memberResult.Error;

                    ekipMemberRepository.Add(memberResult.Value);
                }

                ekipApplicationRepository.Add(application);
                await unitOfWork.SaveChangesAsync(ct);

                await idempotencyService.SetCachedResultAsync(
                    cacheKey,
                    application.Id.ToString("D"),
                    ResultCacheTtl,
                    ct);

                return application.Id;
            }, cancellationToken);
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }
}