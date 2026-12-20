namespace Ekip.Application.DTOs.RateLimiting;

public sealed record RateLimitResultDto(
    bool Allowed,
    int Remaining,
    int RetryAfterSeconds,
    int ResetAfterSeconds);