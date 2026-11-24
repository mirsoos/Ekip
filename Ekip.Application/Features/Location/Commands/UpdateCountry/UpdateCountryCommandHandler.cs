using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Location;
using Ekip.Domain.Errors.Location;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Location.Commands.UpdateCountry;

internal sealed class UpdateCountryCommandHandler(
    ILocationRepository locationRepository,
    ICacheService cacheService,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateCountryCommand>
{
    public async Task<Result> Handle(
        UpdateCountryCommand request,
        CancellationToken cancellationToken)
    {
        var country = await locationRepository.GetCountryByIdAsync(request.CountryId, cancellationToken);
        if (country is null)
            return LocationErrors.CountryNotFound;

        if (await locationRepository.IsCountryIsoCodeTakenAsync(
                request.IsoCode,
                excludeCountryId: country.Id,
                cancellationToken: cancellationToken))
        {
            return LocationErrors.CountryIsoCodeAlreadyExists;
        }

        if (await locationRepository.IsCountryNameTakenAsync(
                request.EnglishName,
                request.NativeName,
                excludeCountryId: country.Id,
                cancellationToken: cancellationToken))
        {
            return LocationErrors.CountryNameAlreadyExists;
        }

        var oldIsoCode = country.IsoCode;
        var wasActive = country.IsActive;

        var updateResult = country.Update(
            nativeName: request.NativeName,
            englishName: request.EnglishName,
            isoCode: request.IsoCode,
            phonePrefix: request.PhonePrefix,
            currencyCode: request.CurrencyCode,
            defaultTimeZoneId: request.DefaultTimeZoneId,
            displayOrder: request.DisplayOrder,
            isActive: request.IsActive);

        if (updateResult.IsFailure)
            return updateResult.Error;

        await unitOfWork.SaveChangesAsync(cancellationToken);

        await cacheService.RemoveAsync(RedisSchemaKey.ActiveCountries(), cancellationToken);
        await cacheService.RemoveAsync(RedisSchemaKey.CountryByIsoCode(oldIsoCode), cancellationToken);

        if (!string.Equals(oldIsoCode, country.IsoCode, StringComparison.Ordinal))
            await cacheService.RemoveAsync(RedisSchemaKey.CountryByIsoCode(country.IsoCode), cancellationToken);

        if (wasActive != country.IsActive)
        {
            await cacheService.RemoveAsync(RedisSchemaKey.ActiveProvincesByCountry(country.Id), cancellationToken);

            var provinceIds = await locationRepository.GetProvinceIdsByCountryAsync(country.Id, cancellationToken);
            foreach (var provinceId in provinceIds)
            {
                await cacheService.RemoveAsync(RedisSchemaKey.ActiveCitiesByProvince(provinceId), cancellationToken);
            }
        }

        return Result.Success();
    }
}