using Ekip.Application.Caching;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Results;
using Ekip.Domain.ValueObjects.User;

namespace Ekip.Application.Helpers;

internal static class OtpTargetHelper
{
    public static Result<string> NormalizeTarget(OtpChannel channel, string rawIdentifier)
    {
        return channel switch
        {
            OtpChannel.Sms => PhoneNumber.Create(rawIdentifier) switch
            {
                { IsSuccess: true } ok => ok.Value.Value,
                var fail => fail.Error
            },
            OtpChannel.Email => Email.Create(rawIdentifier) switch
            {
                { IsSuccess: true } ok => ok.Value.Value,
                var fail => fail.Error
            },
            _ => AuthErrors.InvalidOtpChannel
        };
    }

    public static string BuildStorageKey(OtpPurpose purpose, string normalizedIdentifier) => purpose switch
    {
        OtpPurpose.RegisterVerification => RedisSchemaKey.OtpRegister(normalizedIdentifier),
        OtpPurpose.Login => RedisSchemaKey.OtpLogin(normalizedIdentifier),
        OtpPurpose.ResetPassword => RedisSchemaKey.OtpResetPassword(normalizedIdentifier),
        _ => throw new ArgumentOutOfRangeException(nameof(purpose), purpose, "Unsupported public OTP purpose.")
    };
}