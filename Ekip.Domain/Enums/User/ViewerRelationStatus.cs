namespace Ekip.Domain.Enums.User;

public enum ViewerRelationStatus
{
    None = 0,
    Self = 1,
    Friends = 2,
    PendingOutgoing = 3,
    PendingIncoming = 4,
    BlockedByMe = 5,
    BlockedByTarget = 6
}
