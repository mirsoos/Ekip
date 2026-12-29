using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Ekip.Commands.CancelEkip;

public sealed record CancelEkipCommand(
    Guid EkipId,
    Guid ActorUserId,
    string Reason) : ICommand;