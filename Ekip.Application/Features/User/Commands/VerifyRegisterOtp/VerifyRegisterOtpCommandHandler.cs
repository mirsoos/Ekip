using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Application.Helpers;
using Ekip.Application.Interfaces;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Commands.VerifyRegisterOtp;

internal sealed class VerifyRegisterOtpCommandHandler(
    IOtpService otpService,
    ITokenService tokenService,
    ICacheService cacheService,
    TimeProvider timeProvider) : ICommandHandler<VerifyRegisterOtpCommand, VerifyRegisterOtpResultDto>
{
    public async Task<Result<VerifyRegisterOtpResultDto>> Handle(
        VerifyRegisterOtpCommand request,
        CancellationToken cancellationToken)
    {
        var targetResult = OtpTargetHelper.NormalizeTarget(request.Channel, request.Identifier);
        if (targetResult.IsFailure)
            return targetResult.Error;

        var normalizedTarget = targetResult.Value;
        var storageKey = RedisSchemaKey.OtpRegister(normalizedTarget);

        var verifyResult = await otpService.VerifyAndConsumeAsync(storageKey, request.Code, cancellationToken);
        if (verifyResult.IsFailure)
            return verifyResult.Error;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var tokenTtl = otpService.Policy.VerificationTokenTtl;
        var opaqueToken = tokenService.GenerateOpaqueToken(tokenTtl, utcNow);

        var cacheEntry = new RegisterOtpVerificationCacheEntry(
            Channel: request.Channel,
            Identifier: normalizedTarget,
            VerifiedAtUtc: utcNow,
            ExpiresAtUtc: opaqueToken.ExpiresAtUtc);

        await cacheService.SetAsync(
            RedisSchemaKey.RegisterOtpVerificationToken(opaqueToken.TokenHash),
            cacheEntry,
            tokenTtl,
            cancellationToken);

        return new VerifyRegisterOtpResultDto(opaqueToken.RawToken, opaqueToken.ExpiresAtUtc);
    }
}