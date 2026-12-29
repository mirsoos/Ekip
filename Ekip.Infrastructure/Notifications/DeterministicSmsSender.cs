using Ekip.Application.Interfaces;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Results;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Ekip.Infrastructure.Notifications;

internal sealed class DeterministicSmsSender(
    DeterministicOtpStore otpStore,
    IHostEnvironment hostEnvironment,
    ILogger<DeterministicSmsSender> logger) : ISmsSender
{
    public Task<Result> SendOtpAsync(
        string phoneNumber,
        string code,
        OtpPurpose purpose,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        otpStore.Record(OtpChannel.Sms, purpose, phoneNumber, code);

        if (hostEnvironment.IsDevelopment())
        {
            logger.LogInformation(
                "[DEV ONLY] Deterministic SMS OTP for '{PhoneNumber}' ({Purpose}): {Code}",
                phoneNumber,
                purpose,
                code);
        }
        else
        {
            logger.LogInformation(
                "Deterministic SMS OTP recorded for purpose '{Purpose}'.",
                purpose);
        }

        return Task.FromResult(Result.Success());
    }
}