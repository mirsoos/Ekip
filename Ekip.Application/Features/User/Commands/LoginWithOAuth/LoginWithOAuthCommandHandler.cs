using Ekip.Application.Services.Auth;
using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Extensions;
using Ekip.Domain.Results;
using Ekip.Domain.ValueObjects.User;

namespace Ekip.Application.Features.User.Commands.LoginWithOAuth;

internal sealed class LoginWithOAuthCommandHandler(
    TwoFactorLogin twoFactor,
    IOAuthTokenValidator oauthTokenValidator,
    IUserRepository userRepository,
    IUserSessionIssuer sessionIssuer,
    ITokenService tokenService,
    ICacheService cacheService,
    IIdempotencyService idempotencyService,
    TimeProvider timeProvider) : ICommandHandler<LoginWithOAuthCommand, OAuthLoginResultDto>
{
    private static readonly TimeSpan LoginLockTtl = TimeSpan.FromSeconds(15);

    public async Task<Result<OAuthLoginResultDto>> Handle(
        LoginWithOAuthCommand request,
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

        var oauthLockKey = RedisSchemaKey.OAuthLoginLock(providerKey, identity.ProviderUserId);
        var oauthOwnerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(oauthLockKey, oauthOwnerToken, LoginLockTtl, cancellationToken))
            return AuthErrors.OAuthOperationInProgress;

        try
        {
            var (account, shouldAutoLink) = await ResolveAccountAsync(providerKey, identity, cancellationToken);

            if (account is null)
                return await CreatePendingRegistrationAsync(identity, cancellationToken);

            if (account.AccountStatus == UserAccountStatus.Suspended)
                return AuthErrors.AccountSuspended;

            if (account.AccountStatus == UserAccountStatus.Banned)
                return AuthErrors.AccountBanned;

            var accountId = account.Id;
            var device = new DeviceLoginContext(
                request.DeviceId,
                request.DeviceType,
                request.DeviceName,
                request.AppVersion,
                request.FcmPushToken,
                request.IpAddress);

            if (account.TwoFactorEnabled)
            {
                var challenge = await twoFactor.StartAsync(account, device, identity, cancellationToken);
                if (challenge.IsFailure) return challenge.Error;
                return new OAuthLoginResultDto(false, null, null, null, null, null, null, challenge.Value);
            }

            Func<DateTime, CancellationToken, Task<Result>>? autoLinkAction = shouldAutoLink
                ? (utcNow, ct) => AutoLinkAccountAsync(accountId, providerKey, identity, utcNow, ct)
                : null;

            var tokensResult = await sessionIssuer.IssueForExistingUserAsync(
                accountId,
                device,
                AuthErrors.OAuthOperationInProgress,
                autoLinkAction,
                cancellationToken);

            if (tokensResult.IsFailure)
                return tokensResult.Error;

            return new OAuthLoginResultDto(
                RequiresRegistration: false,
                Tokens: tokensResult.Value,
                RegistrationToken: null,
                RegistrationTokenExpiresAtUtc: null,
                PrefillEmail: null,
                PrefillFirstName: null,
                PrefillLastName: null);
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(oauthLockKey, oauthOwnerToken, CancellationToken.None);
        }
    }

    private async Task<(Domain.Entities.User.UserAccount? Account, bool ShouldAutoLink)> ResolveAccountAsync(
        string providerKey,
        VerifiedOAuthIdentityDto identity,
        CancellationToken cancellationToken)
    {
        var account = await userRepository.GetAccountByOAuthProviderAsync(
            providerKey,
            identity.ProviderUserId,
            cancellationToken);

        if (account is not null)
            return (account, false);

        if (!identity.EmailVerified || string.IsNullOrWhiteSpace(identity.Email))
            return (null, false);

        var emailResult = Email.Create(identity.Email);
        if (emailResult.IsFailure)
            return (null, false);

        var emailMatchedAccount = await userRepository.GetAccountByEmailAsync(emailResult.Value, cancellationToken);
        return (emailMatchedAccount, emailMatchedAccount is not null);
    }

    private async Task<Result<OAuthLoginResultDto>> CreatePendingRegistrationAsync(
        VerifiedOAuthIdentityDto identity,
        CancellationToken cancellationToken)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var ttl = oauthTokenValidator.RegistrationTokenTtl;
        var opaqueToken = tokenService.GenerateOpaqueToken(ttl, utcNow);

        var pendingEntry = new PendingOAuthRegistrationCacheEntry(
            Provider: identity.Provider,
            ProviderUserId: identity.ProviderUserId,
            Email: identity.Email,
            EmailVerified: identity.EmailVerified,
            FirstName: identity.FirstName,
            LastName: identity.LastName,
            ExpiresAtUtc: opaqueToken.ExpiresAtUtc);

        await cacheService.SetAsync(
            RedisSchemaKey.OAuthRegistrationToken(opaqueToken.TokenHash),
            pendingEntry,
            ttl,
            cancellationToken);

        return new OAuthLoginResultDto(
            RequiresRegistration: true,
            Tokens: null,
            RegistrationToken: opaqueToken.RawToken,
            RegistrationTokenExpiresAtUtc: opaqueToken.ExpiresAtUtc,
            PrefillEmail: identity.Email,
            PrefillFirstName: identity.FirstName,
            PrefillLastName: identity.LastName);
    }

    private async Task<Result> AutoLinkAccountAsync(
        Guid accountId,
        string providerKey,
        VerifiedOAuthIdentityDto identity,
        DateTime utcNow,
        CancellationToken ct)
    {
        var trackedAccount = await userRepository.GetAccountByIdForUpdateAsync(accountId, ct);
        if (trackedAccount is null)
            return AuthErrors.InvalidCredentials;

        if (trackedAccount.OAuthProviders.Any(p => p.Provider == providerKey))
            return Result.Success();

        var linkVoResult = OAuthProviderLogin.Create(
            providerKey,
            identity.ProviderUserId,
            identity.Email,
            utcNow);

        if (linkVoResult.IsFailure)
            return linkVoResult.Error;

        return trackedAccount.LinkOAuthProvider(linkVoResult.Value);
    }
}