using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;

namespace Ekip.Application.Features.User.Queries.GetMyAccountOverview;

public sealed record GetMyAccountOverviewQuery(Guid UserId) : IQuery<MyAccountOverviewDto>;