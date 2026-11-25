using Ekip.Domain.Base;

namespace Ekip.Domain.Events.Configuration;

public sealed record SystemSettingChangedDomainEvent(
    Guid SettingId,
    string Key,
    bool IsPublic,
    Guid AdminId,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);