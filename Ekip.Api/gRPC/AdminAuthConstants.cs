namespace Ekip.Api.gRPC;

internal static class AdminAuthConstants
{
    public const string AuthenticationScheme = "AdminBearer";

    public const string AdminBasicPolicy = "AdminBasic";
    public const string AdminMfaPolicy = "AdminMfa";
    public const string SuperAdminMfaPolicy = "SuperAdminMfa";
    public const string ModeratorOrAbovePolicy = "ModeratorOrAbove";
    public const string SupportOrAbovePolicy = "SupportOrAbove";
    public const string CommercialOrAbovePolicy = "CommercialOrAbove";

    public const string ActorTypeClaim = "actor_type";
    public const string AdminActorTypeValue = "admin";
    public const string RoleClaim = "role";
    public const string MfaVerifiedClaim = "mfa_verified";
}