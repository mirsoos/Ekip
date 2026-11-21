using Ekip.Domain.Base;
using Ekip.Domain.Enums.Moderation;

namespace Ekip.Domain.Events.Moderation;
public sealed record AbuseReportResolvedDomainEvent(
    Guid ReportId,
    Guid ReporterId,
    Guid TargetId,
    ReportTargetType TargetType,
    AbuseReportStatus ResolutionStatus,
    Guid ResolvedByAdminId,
    DateTime OccurredOnUtc) : DomainEventBase(Guid.CreateVersion7(), OccurredOnUtc);