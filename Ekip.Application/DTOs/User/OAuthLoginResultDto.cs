namespace Ekip.Application.DTOs.User;
public sealed record OAuthLoginResultDto(
    bool RequiresRegistration,
    AuthTokensDto? Tokens,
    string? RegistrationToken,
    DateTime? RegistrationTokenExpiresAtUtc,
    string? PrefillEmail,
    string? PrefillFirstName,
    string? PrefillLastName,
    TwoFactorChallengeDto? Challenge = null);