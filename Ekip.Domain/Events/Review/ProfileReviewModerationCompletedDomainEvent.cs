using Ekip.Domain.Base;
using Ekip.Domain.Enums.Review;

namespace Ekip.Domain.Events.Review;
public sealed record ProfileReviewModerationCompletedDomainEvent(
    Guid ReviewId,
    Guid TargetUserId,
    int Score,
    ProfileReviewModerationStatus OldStatus,
    ProfileReviewModerationStatus NewStatus,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);