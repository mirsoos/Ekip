using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Moderation.Commands.ResolveAbuseReport;

public sealed record ResolveAbuseReportCommand(
    Guid ReportId,
    Guid AdminId,
    bool PenalizeTarget,
    string AdminNote) : ICommand;