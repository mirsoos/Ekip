using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Location;
using Ekip.Domain.Entities.Location;
using Ekip.Domain.Errors.Location;
using Ekip.Domain.Results;
using Ekip.Domain.ValueObjects.Ekip;

namespace Ekip.Application.Features.Location.Commands.CreateCity;

internal sealed class CreateCityCommandHandler(
    ILocationRepository locationRepository,
    ICacheService cacheService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<CreateCityCommand, Guid>
{
    public async Task<Result<Guid>> Handle(
        CreateCityCommand request,
        CancellationToken cancellationToken)
    {
        var province = await locationRepository.GetProvinceByIdAsync(request.ProvinceId, cancellationToken);
        if (province is null)
            return LocationErrors.ProvinceNotFound;

        if (province.CountryId != request.CountryId)
            return LocationErrors.ProvinceCountryMismatch;

        if (await locationRepository.IsCityNameTakenAsync(
                request.ProvinceId,
                request.EnglishName,
                request.NativeName,
                cancellationToken: cancellationToken))
        {
            return LocationErrors.CityAlreadyExists;
        }

        var centerPointResult = GeoLocation.Create(request.Latitude, request.Longitude);
        if (centerPointResult.IsFailure)
            return centerPointResult.Error;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var createResult = City.Create(
            countryId: request.CountryId,
            provinceId: request.ProvinceId,
            nativeName: request.NativeName,
            englishName: request.EnglishName,
            centerPoint: centerPointResult.Value,
            utcNow: utcNow,
            defaultZoomLevel: request.DefaultZoomLevel,
            displayOrder: request.DisplayOrder,
            isActive: request.IsActive);

        if (createResult.IsFailure)
            return createResult.Error;

        var city = createResult.Value;
        locationRepository.AddCity(city);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await cacheService.RemoveAsync(RedisSchemaKey.ActiveCitiesByProvince(request.ProvinceId), cancellationToken);

        return city.Id;
    }
}