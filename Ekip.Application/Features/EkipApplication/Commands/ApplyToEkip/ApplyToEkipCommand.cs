using Ekip.Application.Contracts;
using Ekip.Domain.Enums.Ekip;

namespace Ekip.Application.Features.EkipApplication.Commands.ApplyToEkip;

public sealed record ApplyToEkipCommand(
    Guid IdempotencyKey,
    Guid EkipId,
    Guid ApplicantId,
    EkipComposition JoinType,
    string IntroNote,
    IReadOnlyCollection<Guid>? CompanionUserIds = null) : ICommand<Guid>;