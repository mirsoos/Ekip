using Ekip.Application.Contracts;

namespace Ekip.Application.Features.EkipApplication.Commands.ApproveEkipApplication;

public sealed record ApproveEkipApplicationCommand(
    Guid IdempotencyKey,
    Guid ApplicationId,
    Guid HostUserId) : ICommand;