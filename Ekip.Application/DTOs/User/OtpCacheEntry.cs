namespace Ekip.Application.DTOs.User;
public sealed record OtpCacheEntry(
    string CodeHash,
    int FailedAttempts,
    DateTime ExpiresAtUtc,
    string? ChallengeHash = null);