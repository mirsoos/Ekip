using Ekip.Domain.Base;
using Ekip.Domain.Enums.Moderation;

namespace Ekip.Domain.Events.Moderation;
public sealed record AbuseReportSubmittedDomainEvent(
    Guid ReportId,
    Guid ReporterId,
    Guid TargetId,
    ReportTargetType TargetType,
    ReportReasonCategory Reason,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);