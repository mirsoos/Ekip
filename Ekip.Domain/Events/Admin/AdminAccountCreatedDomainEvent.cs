using Ekip.Domain.Base;
using Ekip.Domain.Enums.Admin;

namespace Ekip.Domain.Events.Admin;

public sealed record AdminAccountCreatedDomainEvent(
    Guid AdminId,
    string UserName,
    AdminRole Role,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);