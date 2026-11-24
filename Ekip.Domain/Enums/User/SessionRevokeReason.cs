namespace Ekip.Domain.Enums.User
{
    public enum SessionRevokeReason
    {
        UserLogout = 1,
        UserRevokedSession,
        TokenReuseDetected,
        AdminBan,
        PasswordChanged
    }
}
