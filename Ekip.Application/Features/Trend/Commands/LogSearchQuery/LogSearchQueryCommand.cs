using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Trend.Commands.LogSearchQuery;

public sealed record LogSearchQueryCommand(
    Guid CityId,
    string Query,
    int ResultsCount,
    Guid? UserId = null) : ICommand;