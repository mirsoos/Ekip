using Ekip.Domain.Base;

namespace Ekip.Domain.Events.User;
public sealed record UserProfileUpdatedDomainEvent(
    Guid UserId,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);