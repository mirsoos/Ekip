namespace Ekip.Domain.Enums.Admin;

public enum AdminActionType
{
    BanUser = 1,
    UnbanUser,
    ApproveMedia,
    RejectMedia,
    ResolveReport,
    AdjustReputation,
    AdjustWallet,
    UpdateSetting,
    CreateAdmin,
    UpdateAdmin,
    DeactivateAdmin,
    RevokeAdminSessions,
    RefundPayment
}