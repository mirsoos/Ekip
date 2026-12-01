using Ekip.Domain.Enums.User;

namespace Ekip.Application.DTOs.User;
public sealed record PendingOAuthRegistrationCacheEntry(
    OAuthProvider Provider,
    string ProviderUserId,
    string? Email,
    bool EmailVerified,
    string? FirstName,
    string? LastName,
    DateTime ExpiresAtUtc);