using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Ekip.Commands.UnsaveEkip;

public sealed record UnsaveEkipCommand(
    Guid UserId,
    Guid EkipId) : ICommand;