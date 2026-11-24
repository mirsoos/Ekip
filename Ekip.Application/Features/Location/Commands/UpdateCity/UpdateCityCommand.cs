using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Location.Commands.UpdateCity;

public sealed record UpdateCityCommand(
    Guid CityId,
    string NativeName,
    string EnglishName,
    double Latitude,
    double Longitude,
    double DefaultZoomLevel,
    int DisplayOrder,
    bool IsActive) : ICommand;