using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Gamification;

namespace Ekip.Application.Features.Gamification.Commands.ClaimMissionReward;

public sealed record ClaimMissionRewardCommand(
    Guid UserId,
    Guid MissionId) : ICommand<ClaimMissionRewardResultDto>;
