namespace Ekip.Domain.Enums.User;

public enum ViewerRelationStatus
{
    None = 0,
    Self,
    Friends,
    PendingOutgoing,
    PendingIncoming,
    BlockedByMe,
    BlockedByTarget
}
