using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Entities.User;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Commands.BlockUser;

internal sealed class BlockUserCommandHandler(
    IUserRelationRepository userRelationRepository,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<BlockUserCommand>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(15);

    public async Task<Result> Handle(
        BlockUserCommand request,
        CancellationToken cancellationToken)
    {
        var lockKey = RedisSchemaKey.UserRelationLock(request.BlockerId, request.TargetUserId);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return UserErrors.InvalidRelationTransition;

        try
        {
            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            var relation = await userRelationRepository.GetRelationBetweenUsersAsync(
                request.BlockerId,
                request.TargetUserId,
                cancellationToken);

            if (relation is null)
            {
                var blockResult = UserRelation.CreateBlocked(request.BlockerId, request.TargetUserId, utcNow);
                if (blockResult.IsFailure)
                    return blockResult.Error;

                userRelationRepository.Add(blockResult.Value);
            }
            else
            {
                var blockResult = relation.Block(request.BlockerId, utcNow);
                if (blockResult.IsFailure)
                    return blockResult.Error;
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