namespace Ekip.Application.DTOs.User;
public sealed record LinkedOAuthProvidersResultDto(
    bool HasPassword,
    IReadOnlyList<LinkedOAuthProviderDto> Providers);