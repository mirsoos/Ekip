using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Ekip.Commands.KickEkipMember;

public sealed record KickEkipMemberCommand(
    Guid EkipId,
    Guid HostUserId,
    Guid TargetUserId,
    string Reason) : ICommand;