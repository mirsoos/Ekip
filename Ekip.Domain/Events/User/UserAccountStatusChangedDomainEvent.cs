using Ekip.Domain.Base;
using Ekip.Domain.Enums.User;

namespace Ekip.Domain.Events.User;
public sealed record UserAccountStatusChangedDomainEvent(
    Guid UserId,
    UserAccountStatus NewStatus,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);