using Ekip.Domain.Base;

namespace Ekip.Domain.Events.User;
public sealed record UserRegisteredDomainEvent(
    Guid UserId,
    Guid? ReferredById,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);