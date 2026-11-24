using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Entities.User;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Results;
using Ekip.Domain.ValueObjects.User;

namespace Ekip.Application.Features.User.Commands.LoginWithPassword;

internal sealed class LoginWithPasswordCommandHandler(
    IUserRepository userRepository,
    IUserDeviceSessionRepository sessionRepository,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<LoginWithPasswordCommand, AuthTokensDto>
{
    private static readonly TimeSpan DeviceLockTtl = TimeSpan.FromSeconds(15);

    public async Task<Result<AuthTokensDto>> Handle(
        LoginWithPasswordCommand request,
        CancellationToken cancellationToken)
    {
        var account = await FindAccountAsync(request.IdentifierType, request.Identifier, cancellationToken);
        if (account is null || string.IsNullOrWhiteSpace(account.PasswordHash))
            return AuthErrors.InvalidCredentials;

        var isPasswordValid = await passwordHasher.VerifyAsync(
            request.Password,
            account.PasswordHash,
            cancellationToken);

        if (!isPasswordValid)
            return AuthErrors.InvalidCredentials;

        if (account.AccountStatus == UserAccountStatus.Suspended)
            return AuthErrors.AccountSuspended;

        if (account.AccountStatus == UserAccountStatus.Banned)
            return AuthErrors.AccountBanned;

        var normalizedDeviceId = request.DeviceId.Trim();
        var lockKey = RedisSchemaKey.LoginDeviceLock(account.Id, normalizedDeviceId);
        var ownerToken = Guid.NewGuid().ToString("N");

        var lockAcquired = await idempotencyService.TryAcquireLockAsync(
            lockKey,
            ownerToken,
            DeviceLockTtl,
            cancellationToken);

        if (!lockAcquired)
            return AuthErrors.InvalidCredentials;

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                var utcNow = timeProvider.GetUtcNow().UtcDateTime;
                var refreshToken = tokenService.GenerateRefreshToken(utcNow);

                var session = await sessionRepository.GetByUserAndDeviceForUpdateAsync(
                    account.Id,
                    normalizedDeviceId,
                    ct);

                if (session is null)
                {
                    var createResult = UserDeviceSession.Create(
                        userId: account.Id,
                        deviceId: normalizedDeviceId,
                        deviceType: request.DeviceType,
                        refreshTokenHash: refreshToken.TokenHash,
                        expiresAtUtc: refreshToken.ExpiresAtUtc,
                        utcNow: utcNow,
                        deviceName: request.DeviceName,
                        appVersion: request.AppVersion,
                        fcmPushToken: request.FcmPushToken,
                        ipAddress: request.IpAddress);

                    if (createResult.IsFailure)
                        return createResult.Error;

                    session = createResult.Value;
                    sessionRepository.Add(session);
                }
                else
                {
                    var reactivateResult = session.ReactivateForLogin(
                        deviceType: request.DeviceType,
                        newRefreshTokenHash: refreshToken.TokenHash,
                        newExpiresAtUtc: refreshToken.ExpiresAtUtc,
                        utcNow: utcNow,
                        deviceName: request.DeviceName,
                        appVersion: request.AppVersion,
                        fcmPushToken: request.FcmPushToken,
                        ipAddress: request.IpAddress);

                    if (reactivateResult.IsFailure)
                        return reactivateResult.Error;
                }

                await unitOfWork.SaveChangesAsync(ct);

                var accessToken = tokenService.GenerateAccessToken(
                    account.Id,
                    session.Id,
                    session.TokenVersion,
                    utcNow);

                return Result.Success(new AuthTokensDto(
                    UserId: account.Id,
                    SessionId: session.Id,
                    AccessToken: accessToken.Token,
                    AccessTokenExpiresAtUtc: accessToken.ExpiresAtUtc,
                    RefreshToken: refreshToken.RawToken,
                    RefreshTokenExpiresAtUtc: refreshToken.ExpiresAtUtc,
                    TokenVersion: session.TokenVersion));
            }, cancellationToken);
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }

    private async Task<UserAccount?> FindAccountAsync(
        LoginIdentifierType identifierType,
        string identifier,
        CancellationToken cancellationToken)
    {
        switch (identifierType)
        {
            case LoginIdentifierType.Username:
                {
                    var usernameResult = Username.Create(identifier);
                    return usernameResult.IsSuccess
                        ? await userRepository.GetAccountByUsernameAsync(usernameResult.Value, cancellationToken)
                        : null;
                }
            case LoginIdentifierType.Email:
                {
                    var emailResult = Email.Create(identifier);
                    return emailResult.IsSuccess
                        ? await userRepository.GetAccountByEmailAsync(emailResult.Value, cancellationToken)
                        : null;
                }
            case LoginIdentifierType.PhoneNumber:
                {
                    var phoneResult = PhoneNumber.Create(identifier);
                    return phoneResult.IsSuccess
                        ? await userRepository.GetAccountByPhoneNumberAsync(phoneResult.Value, cancellationToken)
                        : null;
                }
            default:
                return null;
        }
    }
}