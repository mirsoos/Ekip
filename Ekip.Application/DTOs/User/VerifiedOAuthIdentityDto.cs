using Ekip.Domain.Enums.User;

namespace Ekip.Application.DTOs.User;

public sealed record VerifiedOAuthIdentityDto(
    OAuthProvider Provider,
    string ProviderUserId,
    string? Email,
    bool EmailVerified,
    string? FirstName,
    string? LastName);