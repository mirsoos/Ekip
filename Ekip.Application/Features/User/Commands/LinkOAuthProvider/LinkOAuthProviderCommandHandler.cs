using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Extensions;
using Ekip.Domain.Results;
using Ekip.Domain.ValueObjects.User;

namespace Ekip.Application.Features.User.Commands.LinkOAuthProvider;

internal sealed class LinkOAuthProviderCommandHandler(
    IOAuthTokenValidator oauthTokenValidator,
    IUserRepository userRepository,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<LinkOAuthProviderCommand>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(15);

    public async Task<Result> Handle(
        LinkOAuthProviderCommand request,
        CancellationToken cancellationToken)
    {
        var identityResult = await oauthTokenValidator.ValidateIdTokenAsync(
            request.Provider,
            request.IdToken,
            cancellationToken);

        if (identityResult.IsFailure)
            return identityResult.Error;

        var identity = identityResult.Value;
        var providerKey = identity.Provider.ToProviderKey();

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

                var linkedElsewhere = await userRepository.IsOAuthProviderLinkedToAnotherUserAsync(
                    providerKey,
                    identity.ProviderUserId,
                    request.UserId,
                    ct);

                if (linkedElsewhere)
                    return AuthErrors.OAuthAccountAlreadyLinkedToAnotherUser;

                var utcNow = timeProvider.GetUtcNow().UtcDateTime;
                var providerVoResult = OAuthProviderLogin.Create(
                    providerKey,
                    identity.ProviderUserId,
                    identity.Email,
                    utcNow);

                if (providerVoResult.IsFailure)
                    return providerVoResult.Error;

                var linkResult = account.LinkOAuthProvider(providerVoResult.Value);
                if (linkResult.IsFailure)
                    return linkResult;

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