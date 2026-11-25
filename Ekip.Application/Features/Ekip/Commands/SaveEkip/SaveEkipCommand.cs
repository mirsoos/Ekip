using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Ekip.Commands.SaveEkip;

public sealed record SaveEkipCommand(
    Guid UserId,
    Guid EkipId) : ICommand<Guid>;