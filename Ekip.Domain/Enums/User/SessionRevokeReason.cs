namespace Ekip.Domain.Enums.User;

public enum SessionRevokeReason
{
    UserLogout,
    UserRevokedSession,
    TokenReuseDetected,
    AdminBan,
    PasswordChanged,
    IpMismatch
}