using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Location;
using Ekip.Domain.Errors.Location;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Location.Commands.UpdateProvince;

internal sealed class UpdateProvinceCommandHandler(
    ILocationRepository locationRepository,
    ICacheService cacheService,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateProvinceCommand>
{
    public async Task<Result> Handle(
        UpdateProvinceCommand request,
        CancellationToken cancellationToken)
    {
        var province = await locationRepository.GetProvinceByIdAsync(request.ProvinceId, cancellationToken);
        if (province is null)
            return LocationErrors.ProvinceNotFound;

        if (await locationRepository.IsProvinceNameTakenAsync(
                province.CountryId,
                request.EnglishName.ValueOr(province.EnglishName),
                request.NativeName.ValueOr(province.NativeName),
                excludeProvinceId: province.Id,
                cancellationToken: cancellationToken))
        {
            return LocationErrors.ProvinceAlreadyExists;
        }

        var updateResult = province.Update(
            nativeName: request.NativeName.ValueOr(province.NativeName),
            englishName: request.EnglishName.ValueOr(province.EnglishName),
            displayOrder: request.DisplayOrder.ValueOr(province.DisplayOrder),
            isActive: request.IsActive.ValueOr(province.IsActive));

        if (updateResult.IsFailure)
            return updateResult.Error;

        await unitOfWork.SaveChangesAsync(cancellationToken);

        await cacheService.RemoveAsync(RedisSchemaKey.ActiveProvincesByCountry(province.CountryId), cancellationToken);
        await cacheService.RemoveAsync(RedisSchemaKey.ActiveCitiesByProvince(province.Id), cancellationToken);

        return Result.Success();
    }
}