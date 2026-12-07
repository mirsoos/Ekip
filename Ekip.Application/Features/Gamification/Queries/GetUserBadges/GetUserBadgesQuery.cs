using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Gamification;

namespace Ekip.Application.Features.Gamification.Queries.GetUserBadges;

public sealed record GetUserBadgesQuery(
    Guid ViewerUserId,
    Guid TargetUserId) : IQuery<IReadOnlyList<UserBadgeDto>>;
