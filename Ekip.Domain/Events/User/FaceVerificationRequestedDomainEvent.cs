using Ekip.Domain.Base;

namespace Ekip.Domain.Events.User;
public sealed record FaceVerificationRequestedDomainEvent(
    Guid AttemptId,
    Guid UserId,
    Guid AvatarAssetId,
    Guid SelfieAssetId,
    bool IsAvatarReVerification,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);