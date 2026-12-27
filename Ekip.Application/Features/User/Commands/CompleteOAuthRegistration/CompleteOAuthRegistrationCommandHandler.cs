using Ekip.Application.Caching;
using Ekip.Application.Services.Auth;
using Ekip.Domain.Enums.User;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Gamification;
using Ekip.Application.Interfaces.Repositories.Subscription;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Extensions;
using Ekip.Domain.Factories;
using Ekip.Domain.Results;
using Ekip.Domain.ValueObjects.User;

namespace Ekip.Application.Features.User.Commands.CompleteOAuthRegistration;

internal sealed class CompleteOAuthRegistrationCommandHandler(
    RegistrationProofs proofs,
    IUserRepository userRepository,
    IGamificationRepository gamificationRepository,
    ISubscriptionRepository subscriptionRepository,
    IReferralCodeGenerator referralCodeGenerator,
    IUserSessionIssuer sessionIssuer,
    ITokenService tokenService,
    ICacheService cacheService,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<CompleteOAuthRegistrationCommand, AuthTokensDto>
{
    private const int MaxReferralCodeAttempts = 5;
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(30);

    public async Task<Result<AuthTokensDto>> Handle(
        CompleteOAuthRegistrationCommand request,
        CancellationToken cancellationToken)
    {
        var tokenHash = tokenService.HashOpaqueToken(request.RegistrationToken);
        var lockKey = RedisSchemaKey.CompleteOAuthRegisterLock(tokenHash);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return AuthErrors.OAuthOperationInProgress;

        try
        {
            var ticketKey = RedisSchemaKey.OAuthRegistrationToken(tokenHash);
            var pending = await cacheService.GetAsync<PendingOAuthRegistrationCacheEntry>(ticketKey, cancellationToken);
            if (pending is null)
                return AuthErrors.OAuthRegistrationTokenInvalidOrExpired;

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;
            if (pending.ExpiresAtUtc <= utcNow)
            {
                await cacheService.RemoveAsync(ticketKey, cancellationToken);
                return AuthErrors.OAuthRegistrationTokenInvalidOrExpired;
            }

            var usernameResult = Username.Create(request.Username);
            if (usernameResult.IsFailure)
                return usernameResult.Error;

            Email? email = null;
            if (!string.IsNullOrWhiteSpace(pending.Email))
            {
                if (!pending.EmailVerified)
                    return AuthErrors.OAuthEmailUnverified;

                var emailResult = Email.Create(pending.Email);
                if (emailResult.IsFailure)
                    return emailResult.Error;
                email = emailResult.Value;
            }

            PhoneNumber? phoneNumber = null;
            if (!string.IsNullOrWhiteSpace(request.PhoneNumber))
            {
                var phoneResult = PhoneNumber.Create(request.PhoneNumber);
                if (phoneResult.IsFailure)
                    return phoneResult.Error;
                phoneNumber = phoneResult.Value;
            }

            if (phoneNumber is not null && !await proofs.MatchesAsync(
                    OtpChannel.Sms, phoneNumber.Value, request.PhoneVerificationToken, cancellationToken))
                return AuthErrors.RegistrationProofInvalid;

            var providerKey = pending.Provider.ToProviderKey();
            var oauthLoginResult = OAuthProviderLogin.Create(
                providerKey,
                pending.ProviderUserId,
                email?.Value,
                utcNow);

            if (oauthLoginResult.IsFailure)
                return oauthLoginResult.Error;

            var device = new DeviceLoginContext(
                request.DeviceId,
                request.DeviceType,
                request.DeviceName,
                request.AppVersion,
                request.FcmPushToken,
                request.IpAddress);

            var tokensResult = await unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                if (await userRepository.GetAccountByOAuthProviderAsync(providerKey, pending.ProviderUserId, ct) is not null)
                    return Result.Failure<AuthTokensDto>(AuthErrors.OAuthAccountAlreadyLinkedToAnotherUser);

                if (await userRepository.IsUsernameTakenAsync(usernameResult.Value, ct))
                    return Result.Failure<AuthTokensDto>(UserErrors.UsernameAlreadyTaken);

                if (email is not null && await userRepository.IsEmailTakenAsync(email, ct))
                    return Result.Failure<AuthTokensDto>(UserErrors.EmailAlreadyTaken);

                if (phoneNumber is not null && await userRepository.IsPhoneNumberTakenAsync(phoneNumber, ct))
                    return Result.Failure<AuthTokensDto>(UserErrors.PhoneNumberAlreadyTaken);

                Guid? referredById = null;
                if (!string.IsNullOrWhiteSpace(request.ReferralCode))
                {
                    var referrerResult = await ResolveReferrerAsync(request.ReferralCode, ct);
                    if (referrerResult.IsFailure)
                        return referrerResult.Error;
                    referredById = referrerResult.Value;
                }

                var freePlan = await subscriptionRepository.GetFreePlanAsync(ct)
                    ?? throw new InvalidOperationException("Default FREE_TIER subscription plan was not found.");

                var referralCodeResult = await GenerateUniqueReferralCodeAsync(ct);
                if (referralCodeResult.IsFailure)
                    return referralCodeResult.Error;

                var registrationResult = UserRegistrationFactory.CreateWithOAuth(
                    username: usernameResult.Value,
                    referralCode: referralCodeResult.Value,
                    initialOAuthProvider: oauthLoginResult.Value,
                    firstName: request.FirstName,
                    lastName: request.LastName,
                    gender: request.UserGender,
                    birthDate: request.BirthDate,
                    utcNow: utcNow,
                    freePlan: freePlan,
                    passwordHash: null,
                    email: email,
                    phoneNumber: phoneNumber,
                    cityId: request.CityId,
                    referredById: referredById);

                if (registrationResult.IsFailure)
                    return registrationResult.Error;

                var bundle = registrationResult.Value;
                var sessionTokensResult = sessionIssuer.CreateInitialSession(bundle.Account.Id, device, utcNow);
                if (sessionTokensResult.IsFailure)
                    return sessionTokensResult.Error;

                userRepository.AddAccount(bundle.Account);
                userRepository.AddProfile(bundle.Profile);
                gamificationRepository.AddSummary(bundle.Summary);
                subscriptionRepository.Add(bundle.Subscription);

                await unitOfWork.SaveChangesAsync(ct);
                return sessionTokensResult;
            }, cancellationToken);

            if (tokensResult.IsSuccess)
            {
                await cacheService.RemoveAsync(ticketKey, CancellationToken.None);
                if (phoneNumber is not null) await proofs.RemoveAsync(request.PhoneVerificationToken!);
            }

            return tokensResult;
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }

    private async Task<Result<Guid>> ResolveReferrerAsync(string referralCode, CancellationToken ct)
    {
        if (!referralCode.TryNormalizeCode(4, 20, out var normalized))
            return UserErrors.ReferralCodeNotFound;

        var referrerId = await userRepository.GetUserIdByReferralCodeAsync(normalized, ct);
        return referrerId is null
            ? UserErrors.ReferralCodeNotFound
            : Result.Success(referrerId.Value);
    }

    private async Task<Result<string>> GenerateUniqueReferralCodeAsync(CancellationToken ct)
    {
        for (var attempt = 0; attempt < MaxReferralCodeAttempts; attempt++)
        {
            var candidate = referralCodeGenerator.Generate();
            if (!await userRepository.IsReferralCodeTakenAsync(candidate, ct))
                return candidate;
        }

        return UserErrors.ReferralCodeGenerationFailed;
    }
}