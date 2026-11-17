using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Commands.RespondFriendRequest;

internal sealed class RespondFriendRequestCommandHandler(
    IUserRelationRepository userRelationRepository,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<RespondFriendRequestCommand>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(15);

    public async Task<Result> Handle(
        RespondFriendRequestCommand request,
        CancellationToken cancellationToken)
    {
        var lockKey = RedisSchemaKey.UserRelationLock(request.ActorUserId, request.RequesterId);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return UserErrors.InvalidRelationTransition;

        try
        {
            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            var relation = await userRelationRepository.GetRelationBetweenUsersAsync(
                request.ActorUserId,
                request.RequesterId,
                cancellationToken);

            if (relation is null)
                return UserErrors.RelationNotFound;

            var responseResult = request.Accept
                ? relation.Accept(request.ActorUserId, utcNow)
                : relation.Reject(request.ActorUserId, utcNow);

            if (responseResult.IsFailure)
                return responseResult.Error;

            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }
}