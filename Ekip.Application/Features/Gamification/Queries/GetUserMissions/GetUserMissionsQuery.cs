using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Gamification;

namespace Ekip.Application.Features.Gamification.Queries.GetUserMissions;

public sealed record GetUserMissionsQuery(Guid UserId) : IQuery<IReadOnlyList<UserMissionDto>>;
