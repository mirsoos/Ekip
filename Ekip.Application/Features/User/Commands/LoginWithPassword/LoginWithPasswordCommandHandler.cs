using Ekip.Application.Services.Auth;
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
    IPasswordHasher passwordHasher,
    IUserSessionIssuer sessionIssuer,
    TwoFactorLogin twoFactor) : ICommandHandler<LoginWithPasswordCommand, LoginResultDto>
{
    public async Task<Result<LoginResultDto>> Handle(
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

        var device = new DeviceLoginContext(request.DeviceId, request.DeviceType,
            request.DeviceName, request.AppVersion, request.FcmPushToken, request.IpAddress);

        if (account.TwoFactorEnabled)
        {
            var challenge = await twoFactor.StartAsync(account, device, null, cancellationToken);
            if (challenge.IsFailure) return challenge.Error;
            return new LoginResultDto(null, challenge.Value);
        }

        var session = await sessionIssuer.IssueForExistingUserAsync(
            account.Id, device, AuthErrors.InvalidCredentials, cancellationToken: cancellationToken);
        if (session.IsFailure) return session.Error;
        return new LoginResultDto(session.Value, null);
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