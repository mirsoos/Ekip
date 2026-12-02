namespace Ekip.Application.DTOs.User;
public sealed record OtpDispatchResultDto(
    DateTime ExpiresAtUtc,
    DateTime ResendAvailableAtUtc,
    int RetryAfterSeconds);