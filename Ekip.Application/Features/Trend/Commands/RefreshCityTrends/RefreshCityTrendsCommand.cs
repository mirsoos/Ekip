using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Trend.Commands.RefreshCityTrends;

public sealed record RefreshCityTrendsCommand(Guid CityId) : ICommand<int>;