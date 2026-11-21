using Ekip.Application.Contracts;
using Ekip.Domain.Enums.Moderation;

namespace Ekip.Application.Features.Moderation.Commands.SubmitAbuseReport;

public sealed record SubmitAbuseReportCommand(
    Guid IdempotencyKey,
    Guid ReporterId,
    Guid TargetId,
    ReportTargetType TargetType,
    ReportReasonCategory Reason,
    string? Description = null,
    IReadOnlyCollection<Guid>? EvidenceMediaAssetIds = null) : ICommand<Guid>;