using Ekip.Domain.Enums.User;

namespace Ekip.Application.DTOs.User;
public sealed record RegisterOtpVerificationCacheEntry(
    OtpChannel Channel,
    string Identifier,
    DateTime VerifiedAtUtc,
    DateTime ExpiresAtUtc);