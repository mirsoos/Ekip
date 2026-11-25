using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Admin.Commands.RevokeAllAdminSessions;

public sealed record RevokeAllAdminSessionsCommand(
    Guid ActorAdminId,
    Guid TargetAdminId,
    string ActorIpAddress,
    string? Reason = null) : ICommand<int>;