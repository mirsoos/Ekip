using Ekip.Application.Contracts;

namespace Ekip.Application.Features.EkipApplication.Commands.RejectEkipApplication;

public sealed record RejectEkipApplicationCommand(
    Guid IdempotencyKey,
    Guid ApplicationId,
    Guid HostUserId,
    string? Reason = null) : ICommand;