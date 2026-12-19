using Ekip.Application.Extensions;
using Ekip.Domain.Entities.Gamification;
using Ekip.Domain.Errors.Gamification;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Gamification.Commands.ClaimMissionReward;

public sealed class ClaimMissionRewardCommandValidator : AbstractValidator<ClaimMissionRewardCommand>
{
    public ClaimMissionRewardCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.MissionId)
            .NotEmpty()
            .WithError(GamificationErrors.InvalidMissionId);

        RuleFor(x => x.PeriodKey)
            .Must(key => !string.IsNullOrWhiteSpace(key) && key.Trim().Length <= UserMissionProgress.MaxPeriodKeyLength)
            .When(x => x.PeriodKey is not null)
            .WithError(GamificationErrors.InvalidPeriodKey);
    }
}