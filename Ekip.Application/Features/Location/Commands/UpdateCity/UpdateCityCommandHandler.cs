using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Location;
using Ekip.Domain.Errors.Location;
using Ekip.Domain.Results;
using Ekip.Domain.ValueObjects.Ekip;

namespace Ekip.Application.Features.Location.Commands.UpdateCity;

internal sealed class UpdateCityCommandHandler(
    ILocationRepository locationRepository,
    ICacheService cacheService,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateCityCommand>
{
    public async Task<Result> Handle(
        UpdateCityCommand request,
        CancellationToken cancellationToken)
    {
        var city = await locationRepository.GetCityByIdAsync(request.CityId, cancellationToken);
        if (city is null)
            return LocationErrors.CityNotFound;

        if (await locationRepository.IsCityNameTakenAsync(
                city.ProvinceId,
                request.EnglishName,
                request.NativeName,
                excludeCityId: city.Id,
                cancellationToken: cancellationToken))
        {
            return LocationErrors.CityAlreadyExists;
        }

        var centerPointResult = GeoLocation.Create(request.Latitude, request.Longitude);
        if (centerPointResult.IsFailure)
            return centerPointResult.Error;

        var updateResult = city.Update(
            nativeName: request.NativeName,
            englishName: request.EnglishName,
            centerPoint: centerPointResult.Value,
            defaultZoomLevel: request.DefaultZoomLevel,
            displayOrder: request.DisplayOrder,
            isActive: request.IsActive);

        if (updateResult.IsFailure)
            return updateResult.Error;

        await unitOfWork.SaveChangesAsync(cancellationToken);

        await cacheService.RemoveAsync(RedisSchemaKey.ActiveCitiesByProvince(city.ProvinceId), cancellationToken);

        return Result.Success();
    }
}