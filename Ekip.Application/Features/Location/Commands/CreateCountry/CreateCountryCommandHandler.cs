using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Location;
using Ekip.Domain.Entities.Location;
using Ekip.Domain.Errors.Location;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Location.Commands.CreateCountry;

internal sealed class CreateCountryCommandHandler(
    ILocationRepository locationRepository,
    ICacheService cacheService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<CreateCountryCommand, Guid>
{
    public async Task<Result<Guid>> Handle(
        CreateCountryCommand request,
        CancellationToken cancellationToken)
    {
        if (await locationRepository.IsCountryIsoCodeTakenAsync(request.IsoCode, cancellationToken: cancellationToken))
            return LocationErrors.CountryIsoCodeAlreadyExists;

        if (await locationRepository.IsCountryNameTakenAsync(
                request.EnglishName,
                request.NativeName,
                cancellationToken: cancellationToken))
        {
            return LocationErrors.CountryNameAlreadyExists;
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var createResult = Country.Create(
            nativeName: request.NativeName,
            englishName: request.EnglishName,
            isoCode: request.IsoCode,
            phonePrefix: request.PhonePrefix,
            currencyCode: request.CurrencyCode,
            defaultTimeZoneId: request.DefaultTimeZoneId,
            utcNow: utcNow,
            displayOrder: request.DisplayOrder,
            isActive: request.IsActive);

        if (createResult.IsFailure)
            return createResult.Error;

        var country = createResult.Value;
        locationRepository.AddCountry(country);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await cacheService.RemoveAsync(RedisSchemaKey.ActiveCountries(), cancellationToken);
        await cacheService.RemoveAsync(RedisSchemaKey.CountryByIsoCode(country.IsoCode), cancellationToken);

        return country.Id;
    }
}