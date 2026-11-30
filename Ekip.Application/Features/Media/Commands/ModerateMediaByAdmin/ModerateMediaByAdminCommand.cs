using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Media.Commands.ModerateMediaByAdmin;

public sealed record ModerateMediaByAdminCommand(
    Guid ActorAdminId,
    string ActorIpAddress,
    Guid MediaAssetId,
    bool Approve,
    string? Reason = null) : ICommand;