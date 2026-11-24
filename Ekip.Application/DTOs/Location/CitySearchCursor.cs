namespace Ekip.Application.DTOs.Location;
public readonly record struct CitySearchCursor(
    int DisplayOrder,
    Guid Id);