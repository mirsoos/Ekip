namespace Ekip.Application.DTOs.User;
public sealed record LinkedOAuthProviderDto(
    string Provider,
    string? Email,
    DateTime LinkedAtUtc);