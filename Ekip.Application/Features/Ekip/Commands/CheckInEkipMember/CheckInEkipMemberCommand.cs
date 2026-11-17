using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Ekip.Commands.CheckInEkipMember;

public sealed record CheckInEkipMemberCommand(
    Guid IdempotencyKey,
    Guid EkipId,
    Guid UserId,
    double Latitude,
    double Longitude) : ICommand;