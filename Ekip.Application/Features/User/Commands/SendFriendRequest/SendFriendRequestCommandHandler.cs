using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Entities.User;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Commands.SendFriendRequest;

internal sealed class SendFriendRequestCommandHandler(
    IUserRelationRepository userRelationRepository,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<SendFriendRequestCommand>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(15);

    public async Task<Result> Handle(
        SendFriendRequestCommand request,
        CancellationToken cancellationToken)
    {
        var lockKey = RedisSchemaKey.UserRelationLock(request.RequesterId, request.TargetUserId);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return UserErrors.InvalidRelationTransition;

        try
        {
            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            var relation = await userRelationRepository.GetRelationBetweenUsersAsync(
                request.RequesterId,
                request.TargetUserId,
                cancellationToken);

            if (relation is null)
            {
                var createResult = UserRelation.SendRequest(request.RequesterId, request.TargetUserId, utcNow);
                if (createResult.IsFailure)
                    return createResult.Error;

                userRelationRepository.Add(createResult.Value);
            }
            else
            {
                if (relation.Status == UserRelationStatus.Blocked)
                {
                    return relation.RequesterId == request.RequesterId
                        ? UserErrors.InvalidRelationTransition
                        : UserErrors.BlockedByUser;
                }

                if (relation.Status == UserRelationStatus.Accepted)
                    return UserErrors.RelationAlreadyAccepted;

                if (relation.Status == UserRelationStatus.Pending)
                {
                    if (relation.RequesterId == request.RequesterId)
                        return UserErrors.RelationAlreadyPending;

                    var acceptResult = relation.Accept(request.RequesterId, utcNow);
                    if (acceptResult.IsFailure)
                        return acceptResult.Error;
                }
                else if (relation.Status is UserRelationStatus.Rejected or UserRelationStatus.UnFollowed)
                {
                    var reRequestResult = relation.ReRequest(request.RequesterId, utcNow);
                    if (reRequestResult.IsFailure)
                        return reRequestResult.Error;
                }
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }
}