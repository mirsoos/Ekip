using Ekip.Application.DTOs.User;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Interfaces;

public interface IOAuthTokenValidator
{
    TimeSpan RegistrationTokenTtl { get; }

    Task<Result<VerifiedOAuthIdentityDto>> ValidateIdTokenAsync(
        OAuthProvider provider,
        string idToken,
        CancellationToken cancellationToken = default);
}