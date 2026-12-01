namespace Ekip.Application.DTOs.User;

public sealed record OpaqueTokenResult(
    string RawToken,
    string TokenHash,
    DateTime ExpiresAtUtc);