using Ekip.Domain.Enums.User;

namespace Ekip.Domain.Extensions;

public static class OAuthProviderExtensions
{
    public static string ToProviderKey(this OAuthProvider provider) => provider switch
    {
        OAuthProvider.Google => "google",
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, "Unsupported OAuth provider.")
    };
}