using Microsoft.Extensions.Configuration;

namespace Ekip.Infrastructure.Security.Otp;

public sealed class OtpOptions
{
    public const string SectionName = "Otp";

    public int CodeLength { get; init; } = 6;
    public int CodeExpirationMinutes { get; init; } = 3;
    public int ResendCooldownSeconds { get; init; } = 60;
    public int MaxVerifyAttempts { get; init; } = 5;
    public int VerificationTokenExpirationMinutes { get; init; } = 10;

    public static OtpOptions FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);

        var options = new OtpOptions
        {
            CodeLength = int.TryParse(section[nameof(CodeLength)], out var len) ? len : 6,
            CodeExpirationMinutes = int.TryParse(section[nameof(CodeExpirationMinutes)], out var exp) ? exp : 3,
            ResendCooldownSeconds = int.TryParse(section[nameof(ResendCooldownSeconds)], out var cd) ? cd : 60,
            MaxVerifyAttempts = int.TryParse(section[nameof(MaxVerifyAttempts)], out var max) ? max : 5,
            VerificationTokenExpirationMinutes = int.TryParse(section[nameof(VerificationTokenExpirationMinutes)], out var vt) ? vt : 10
        };

        options.Validate();
        return options;
    }

    public void Validate()
    {
        if (CodeLength is < 4 or > 8)
            throw new InvalidOperationException("Otp:CodeLength must be between 4 and 8.");

        if (CodeExpirationMinutes is < 1 or > 30)
            throw new InvalidOperationException("Otp:CodeExpirationMinutes must be between 1 and 30.");

        if (ResendCooldownSeconds is < 10 or > 600)
            throw new InvalidOperationException("Otp:ResendCooldownSeconds must be between 10 and 600.");

        if (MaxVerifyAttempts is < 1 or > 10)
            throw new InvalidOperationException("Otp:MaxVerifyAttempts must be between 1 and 10.");

        if (VerificationTokenExpirationMinutes is < 1 or > 60)
            throw new InvalidOperationException("Otp:VerificationTokenExpirationMinutes must be between 1 and 60.");
    }
}