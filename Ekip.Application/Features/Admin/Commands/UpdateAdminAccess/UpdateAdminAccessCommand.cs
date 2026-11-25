using Ekip.Application.Contracts;
using Ekip.Domain.Enums.Admin;

namespace Ekip.Application.Features.Admin.Commands.UpdateAdminAccess;

public sealed record UpdateAdminAccessCommand(
    Guid ActorAdminId,
    string ActorIpAddress,
    Guid TargetAdminId,
    AdminRole Role,
    IReadOnlyList<string>? AllowedIps,
    IReadOnlyList<string>? Permissions,
    bool IsActive,
    string? Reason = null) : ICommand;