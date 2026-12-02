using Ekip.Application.Interfaces;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Results;
using Microsoft.Extensions.Logging;

namespace Ekip.Infrastructure.Notifications;

internal sealed class DeterministicEmailSender(
    DeterministicOtpStore otpStore,
    ILogger<DeterministicEmailSender> logger) : IEmailSender
{
    public Task<Result> SendOtpAsync(
        string email,
        string code,
        OtpPurpose purpose,
        TimeSpan expiresIn,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        otpStore.Record(OtpChannel.Email, purpose, email, code);
        logger.LogInformation(
            "Deterministic Email OTP recorded for purpose '{Purpose}'.",
            purpose);

        return Task.FromResult(Result.Success());
    }
}