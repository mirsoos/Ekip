using Ekip.Application.DTOs.User;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Interfaces;

public interface IOtpService
{
    OtpPolicySnapshot Policy { get; }

    Task<Result<OtpDispatchResultDto>> SendAsync(
        OtpPurpose purpose,
        OtpChannel channel,
        string targetIdentifier,
        string storageKey,
        CancellationToken cancellationToken = default,
        string? challengeHash = null);

    Task<Result> VerifyAndConsumeAsync(
        string storageKey,
        string code,
        CancellationToken cancellationToken = default,
        string? challengeHash = null);

    OtpDispatchResultDto CreateNeutralDispatchResponse();
}