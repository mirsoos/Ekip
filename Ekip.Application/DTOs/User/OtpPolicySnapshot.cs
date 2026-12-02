namespace Ekip.Application.DTOs.User;
public sealed record OtpPolicySnapshot(
    int CodeLength,
    TimeSpan CodeExpiration,
    TimeSpan ResendCooldown,
    int MaxVerifyAttempts,
    TimeSpan VerificationTokenTtl);