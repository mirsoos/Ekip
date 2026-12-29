using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Ekip.Commands.LeaveEkip;

public sealed record LeaveEkipCommand(
    Guid EkipId,
    Guid UserId) : ICommand;