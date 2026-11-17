using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Ekip;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Results;
using Ekip.Domain.ValueObjects.Ekip;

namespace Ekip.Application.Features.Ekip.Commands.CheckInEkipMember;

internal sealed class CheckInEkipMemberCommandHandler(
    IEkipRepository ekipRepository,
    IEkipMemberRepository ekipMemberRepository,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<CheckInEkipMemberCommand>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ResultCacheTtl = TimeSpan.FromMinutes(10);

    public async Task<Result> Handle(
        CheckInEkipMemberCommand request,
        CancellationToken cancellationToken)
    {
        var cacheKey = RedisSchemaKey.CheckInIdempotency(request.UserId, request.IdempotencyKey);
        var cached = await idempotencyService.GetCachedResultAsync(cacheKey, cancellationToken);
        if (cached is not null)
            return Result.Success();

        var lockKey = RedisSchemaKey.CheckInLock(request.UserId, request.EkipId);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return EkipErrors.CreationInProgress;

        try
        {
            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            var ekip = await ekipRepository.GetByIdAsync(request.EkipId, cancellationToken);
            if (ekip is null)
                return EkipErrors.EkipNotFound;

            if (ekip.LifecycleStatus is EkipLifecycleStatus.Canceled or EkipLifecycleStatus.WaitingHostCompanions)
                return EkipErrors.InvalidLifecycleTransition;

            var member = await ekipMemberRepository.GetByEkipAndUserIdAsync(request.EkipId, request.UserId, cancellationToken);
            if (member is null)
                return EkipErrors.MemberNotActive;

            var userLocationResult = GeoLocation.Create(request.Latitude, request.Longitude);
            if (userLocationResult.IsFailure)
                return userLocationResult.Error;

            var checkInResult = member.CheckIn(
                userLocation: userLocationResult.Value,
                exactEkipLocation: ekip.ExactLocationPoint,
                eventStartDateTimeUtc: ekip.EventDateTimeUtc,
                eventEndDateTimeUtc: ekip.EventEndDateTimeUtc,
                utcNow: utcNow,
                maxAllowedDistanceMeters: 500.0);

            if (checkInResult.IsFailure)
                return checkInResult.Error;

            await unitOfWork.SaveChangesAsync(cancellationToken);

            await idempotencyService.SetCachedResultAsync(
                cacheKey,
                "CHECKED_IN",
                ResultCacheTtl,
                cancellationToken);

            return Result.Success();
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }
}