using System.Globalization;
using System.Security.Cryptography;
using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces;

namespace Ekip.Infrastructure.Security.Otp;

internal sealed class CryptoOtpCodeGenerator : IOtpCodeGenerator
{
    private readonly int _maxExclusive;
    private readonly string _format;

    public OtpPolicySnapshot Policy { get; }

    public CryptoOtpCodeGenerator(OtpOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();

        _maxExclusive = (int)Math.Pow(10, options.CodeLength);
        _format = $"D{options.CodeLength}";

        Policy = new OtpPolicySnapshot(
            CodeLength: options.CodeLength,
            CodeExpiration: TimeSpan.FromMinutes(options.CodeExpirationMinutes),
            ResendCooldown: TimeSpan.FromSeconds(options.ResendCooldownSeconds),
            MaxVerifyAttempts: options.MaxVerifyAttempts,
            VerificationTokenTtl: TimeSpan.FromMinutes(options.VerificationTokenExpirationMinutes));
    }

    public string GenerateCode()
    {
        var value = RandomNumberGenerator.GetInt32(0, _maxExclusive);
        return value.ToString(_format, CultureInfo.InvariantCulture);
    }
}