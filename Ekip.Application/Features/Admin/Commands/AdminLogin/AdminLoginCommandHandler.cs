using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Admin;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Admin;
using Ekip.Domain.Entities.Admin;
using Ekip.Domain.Errors.Admin;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Admin.Commands.AdminLogin;

internal sealed class AdminLoginCommandHandler(
    IAdminRepository adminRepository,
    IPasswordHasher passwordHasher,
    IAdminTokenService adminTokenService,
    ITotpService totpService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<AdminLoginCommand, AdminAuthTokensDto>
{
    public async Task<Result<AdminAuthTokensDto>> Handle(
        AdminLoginCommand request,
        CancellationToken cancellationToken)
    {
        var outcome = await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var admin = await adminRepository.GetByUserNameForUpdateAsync(request.UserName, ct);
            if (admin is null)
                return LoginOutcome.Failed(AdminErrors.InvalidCredentials);

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            if (!admin.IsActive)
                return LoginOutcome.Failed(AdminErrors.AccountInactive);

            if (admin.IsLockedOutAt(utcNow))
                return LoginOutcome.Failed(AdminErrors.AccountLocked);

            if (!admin.IsIpAllowed(request.IpAddress))
                return LoginOutcome.Failed(AdminErrors.IpNotAllowed);

            var isPasswordValid = await passwordHasher.VerifyAsync(
                request.Password,
                admin.PasswordHash,
                ct);

            if (!isPasswordValid)
            {
                admin.RecordFailedLogin(utcNow);
                await unitOfWork.SaveChangesAsync(ct);

                var error = admin.IsLockedOutAt(utcNow)
                    ? AdminErrors.AccountLocked
                    : AdminErrors.InvalidCredentials;

                return LoginOutcome.Failed(error);
            }

            if (admin.IsTwoFactorActivated)
            {
                if (string.IsNullOrWhiteSpace(request.TotpCode))
                    return LoginOutcome.Failed(AdminErrors.TwoFactorRequired);

                if (string.IsNullOrWhiteSpace(admin.TotpSecret) ||
                    !totpService.VerifyCode(admin.TotpSecret, request.TotpCode, utcNow))
                {
                    admin.RecordFailedLogin(utcNow);
                    await unitOfWork.SaveChangesAsync(ct);

                    var error = admin.IsLockedOutAt(utcNow)
                        ? AdminErrors.AccountLocked
                        : AdminErrors.InvalidTotpCode;

                    return LoginOutcome.Failed(error);
                }
            }

            admin.RecordSuccessfulLogin(utcNow);

            var refreshToken = adminTokenService.GenerateRefreshToken(utcNow);
            var sessionResult = AdminSession.Create(
                adminId: admin.Id,
                refreshTokenHash: refreshToken.TokenHash,
                ipAddress: request.IpAddress,
                expiresAtUtc: refreshToken.ExpiresAtUtc,
                utcNow: utcNow,
                userAgent: request.UserAgent);

            if (sessionResult.IsFailure)
                return LoginOutcome.Failed(sessionResult.Error);

            var session = sessionResult.Value;
            adminRepository.AddSession(session);
            await unitOfWork.SaveChangesAsync(ct);

            var accessToken = adminTokenService.GenerateAccessToken(
                adminId: admin.Id,
                sessionId: session.Id,
                role: admin.Role,
                tokenVersion: session.TokenVersion,
                permissions: admin.Permissions,
                isMfaVerified: admin.IsTwoFactorActivated,
                utcNow: utcNow);

            var dto = new AdminAuthTokensDto(
                AdminId: admin.Id,
                SessionId: session.Id,
                Role: admin.Role,
                AccessToken: accessToken.Token,
                AccessTokenExpiresAtUtc: accessToken.ExpiresAtUtc,
                RefreshToken: refreshToken.RawToken,
                RefreshTokenExpiresAtUtc: refreshToken.ExpiresAtUtc,
                TokenVersion: session.TokenVersion,
                RequiresTwoFactorSetup: !admin.IsTwoFactorActivated);

            return LoginOutcome.Succeeded(dto);
        }, cancellationToken);

        return outcome.Result;
    }

    private sealed record LoginOutcome(Result<AdminAuthTokensDto> Result)
    {
        public static LoginOutcome Succeeded(AdminAuthTokensDto dto) =>
            new(Result<AdminAuthTokensDto>.Success(dto));

        public static LoginOutcome Failed(Error error) =>
            new(Result<AdminAuthTokensDto>.Failure(error));
    }
}