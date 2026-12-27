using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Application.Services.Auth;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Extensions;
using Ekip.Domain.Results;
using Ekip.Domain.ValueObjects.User;

namespace Ekip.Application.Features.User.Commands.CompleteTwoFactorLogin;

internal sealed class CompleteTwoFactorLoginCommandHandler(
    TwoFactorLogin challenges, IUserSessionIssuer sessions, IUserRepository users)
    : ICommandHandler<CompleteTwoFactorLoginCommand, AuthTokensDto>
{
    public async Task<Result<AuthTokensDto>> Handle(CompleteTwoFactorLoginCommand request, CancellationToken ct)
    {
        var result = await challenges.ConsumeAsync(request.ChallengeToken, request.DeviceId, request.Code, ct);
        if (result.IsFailure) return result.Error;
        var pending = result.Value;
        return await sessions.IssueForExistingUserAsync(
            pending.UserId, pending.Device, AuthErrors.OtpOperationInProgress,
            (now, token) => CheckAccountAsync(pending, now, token), ct);
    }

    private async Task<Result> CheckAccountAsync(PendingLogin pending, DateTime now, CancellationToken ct)
    {
        var account = await users.GetAccountByIdForUpdateAsync(pending.UserId, ct);
        if (account is null || !account.TwoFactorEnabled ||
            account.AccountStatus is UserAccountStatus.Suspended or UserAccountStatus.Banned)
            return AuthErrors.InvalidCredentials;

        var target = pending.Channel == OtpChannel.Sms ? account.PhoneNumber?.Value : account.Email?.Value;
        if (target != pending.Target) return AuthErrors.InvalidCredentials;

        if (pending.OAuth is not { } identity) return Result.Success();
        var provider = identity.Provider.ToProviderKey();
        var linked = account.OAuthProviders.FirstOrDefault(x => x.Provider == provider);
        if (linked is not null)
            return linked.ProviderUserId == identity.ProviderUserId ? Result.Success() : AuthErrors.InvalidCredentials;

        if (!identity.EmailVerified || account.Email is null ||
            !string.Equals(identity.Email?.Trim(), account.Email.Value, StringComparison.OrdinalIgnoreCase))
            return AuthErrors.InvalidCredentials;

        var login = OAuthProviderLogin.Create(provider, identity.ProviderUserId, identity.Email, now);
        return login.IsFailure ? login.Error : account.LinkOAuthProvider(login.Value);
    }
}
