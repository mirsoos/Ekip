using Ekip.Domain.Base;
using Ekip.Domain.Enums.User;

namespace Ekip.Domain.Events.User;

public sealed record UserLoggedInFromNewDeviceDomainEvent(
    Guid SessionId,
    Guid UserId,
    string DeviceId,
    DeviceType DeviceType,
    string? DeviceName,
    string? IpAddress,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);