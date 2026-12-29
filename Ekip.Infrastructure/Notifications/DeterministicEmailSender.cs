using Ekip.Application.Interfaces;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Results;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Ekip.Infrastructure.Notifications;

internal sealed class DeterministicEmailSender(
    DeterministicOtpStore otpStore,
    IHostEnvironment hostEnvironment,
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

        if (hostEnvironment.IsDevelopment())
        {
            logger.LogInformation(
                "[DEV ONLY] Deterministic Email OTP for '{Email}' ({Purpose}): {Code}",
                email,
                purpose,
                code);
        }
        else
        {
            logger.LogInformation(
                "Deterministic Email OTP recorded for purpose '{Purpose}'.",
                purpose);
        }

        return Task.FromResult(Result.Success());
    }
}