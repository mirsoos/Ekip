using Ekip.Domain.Base;

namespace Ekip.Domain.Events.Review;
public sealed record ProfileReviewSubmittedDomainEvent(
    Guid ReviewId,
    Guid TargetUserId,
    Guid AuthorUserId,
    Guid EkipId,
    int Score,
    bool RequiresAiScan,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);