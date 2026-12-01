using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Extensions;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Commands.UnlinkOAuthProvider;

internal sealed class UnlinkOAuthProviderCommandHandler(
    IUserRepository userRepository,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork) : ICommandHandler<UnlinkOAuthProviderCommand>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(15);

    public async Task<Result> Handle(
        UnlinkOAuthProviderCommand request,
        CancellationToken cancellationToken)
    {
        var lockKey = RedisSchemaKey.OAuthLinkLock(request.UserId);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return AuthErrors.OAuthOperationInProgress;

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                var account = await userRepository.GetAccountByIdForUpdateAsync(request.UserId, ct);
                if (account is null)
                    return Result.Failure(UserErrors.UserNotFound);

                var unlinkResult = account.UnlinkOAuthProvider(request.Provider.ToProviderKey());
                if (unlinkResult.IsFailure)
                    return unlinkResult;

                await unitOfWork.SaveChangesAsync(ct);
                return Result.Success();
            }, cancellationToken);
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }
}