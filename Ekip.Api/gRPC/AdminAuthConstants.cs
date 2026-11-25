namespace Ekip.Api.gRPC;

internal static class AdminAuthConstants
{
    public const string AuthenticationScheme = "AdminBearer";
    public const string AdminOnlyPolicy = "AdminOnly";
    public const string SuperAdminOnlyPolicy = "SuperAdminOnly";
    public const string ActorTypeClaim = "actor_type";
    public const string AdminActorTypeValue = "admin";
    public const string RoleClaim = "role";
}