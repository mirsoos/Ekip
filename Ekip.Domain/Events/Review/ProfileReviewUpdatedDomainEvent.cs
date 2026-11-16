using Ekip.Domain.Base;
using Ekip.Domain.Enums.Review;

namespace Ekip.Domain.Events.Review;
public sealed record ProfileReviewUpdatedDomainEvent(
    Guid ReviewId,
    Guid TargetUserId,
    int OldScore,
    ProfileReviewModerationStatus OldStatus,
    int NewScore,
    ProfileReviewModerationStatus NewStatus,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);