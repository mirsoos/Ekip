using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Location.Commands.CreateCity;

public sealed record CreateCityCommand(
    Guid CountryId,
    Guid ProvinceId,
    string NativeName,
    string EnglishName,
    double Latitude,
    double Longitude,
    double DefaultZoomLevel = 12.0,
    int DisplayOrder = 0,
    bool IsActive = true) : ICommand<Guid>;