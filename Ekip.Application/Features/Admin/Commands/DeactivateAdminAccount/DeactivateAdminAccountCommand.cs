using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Admin.Commands.DeactivateAdminAccount;

public sealed record DeactivateAdminAccountCommand(
    Guid ActorAdminId,
    string ActorIpAddress,
    Guid TargetAdminId,
    string? Reason = null) : ICommand;