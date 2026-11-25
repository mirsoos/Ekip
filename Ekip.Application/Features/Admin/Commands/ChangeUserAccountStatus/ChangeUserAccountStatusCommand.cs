using Ekip.Application.Contracts;
using Ekip.Domain.Enums.User;

namespace Ekip.Application.Features.Admin.Commands.ChangeUserAccountStatus;

public sealed record ChangeUserAccountStatusCommand(
    Guid ActorAdminId,
    string ActorIpAddress,
    Guid TargetUserId,
    UserAccountStatus NewStatus,
    string? Reason = null) : ICommand;