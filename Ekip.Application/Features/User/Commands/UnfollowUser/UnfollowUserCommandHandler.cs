using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Commands.UnfollowUser;

internal sealed class UnfollowUserCommandHandler(
    IUserRelationRepository userRelationRepository,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<UnfollowUserCommand>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(15);

    public async Task<Result> Handle(
        UnfollowUserCommand request,
        CancellationToken cancellationToken)
    {
        var lockKey = RedisSchemaKey.UserRelationLock(request.ActorUserId, request.TargetUserId);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return UserErrors.InvalidRelationTransition;

        try
        {
            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            var relation = await userRelationRepository.GetRelationBetweenUsersAsync(
                request.ActorUserId,
                request.TargetUserId,
                cancellationToken);

            if (relation is null)
                return UserErrors.RelationNotFound;

            var unfollowResult = relation.Unfollow(request.ActorUserId, utcNow);
            if (unfollowResult.IsFailure)
                return unfollowResult.Error;

            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }
}