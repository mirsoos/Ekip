using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Location;
using Ekip.Domain.Entities.Location;
using Ekip.Domain.Errors.Location;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Location.Commands.CreateProvince;

internal sealed class CreateProvinceCommandHandler(
    ILocationRepository locationRepository,
    ICacheService cacheService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<CreateProvinceCommand, Guid>
{
    public async Task<Result<Guid>> Handle(
        CreateProvinceCommand request,
        CancellationToken cancellationToken)
    {
        if (!await locationRepository.CountryExistsAsync(request.CountryId, cancellationToken))
            return LocationErrors.CountryNotFound;

        if (await locationRepository.IsProvinceNameTakenAsync(
                request.CountryId,
                request.EnglishName,
                request.NativeName,
                cancellationToken: cancellationToken))
        {
            return LocationErrors.ProvinceAlreadyExists;
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var createResult = Province.Create(
            countryId: request.CountryId,
            nativeName: request.NativeName,
            englishName: request.EnglishName,
            utcNow: utcNow,
            displayOrder: request.DisplayOrder,
            isActive: request.IsActive);

        if (createResult.IsFailure)
            return createResult.Error;

        var province = createResult.Value;
        locationRepository.AddProvince(province);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await cacheService.RemoveAsync(RedisSchemaKey.ActiveProvincesByCountry(request.CountryId), cancellationToken);

        return province.Id;
    }
}