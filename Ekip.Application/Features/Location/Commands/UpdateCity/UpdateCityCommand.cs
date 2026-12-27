using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Location.Commands.UpdateCity;

public sealed record UpdateCityCommand(
    Guid CityId,
    PatchField<string> NativeName,
    PatchField<string> EnglishName,
    PatchField<double> Latitude,
    PatchField<double> Longitude,
    PatchField<double> DefaultZoomLevel,
    PatchField<int> DisplayOrder,
    PatchField<bool> IsActive) : ICommand;