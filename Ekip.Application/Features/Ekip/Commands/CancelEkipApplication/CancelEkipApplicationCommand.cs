using Ekip.Application.Contracts;

namespace Ekip.Application.Features.EkipApplication.Commands.CancelEkipApplication;

public sealed record CancelEkipApplicationCommand(
    Guid ApplicationId,
    Guid ApplicantUserId) : ICommand;