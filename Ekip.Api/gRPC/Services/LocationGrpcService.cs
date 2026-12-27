using Ekip.Api.Grpc.Location;
using Ekip.Application.DTOs.Location;
using Ekip.Application.Features.Location.Commands.CreateCity;
using Ekip.Application.Features.Location.Commands.CreateCountry;
using Ekip.Application.Features.Location.Commands.CreateProvince;
using Ekip.Application.Features.Location.Commands.UpdateCity;
using Ekip.Application.Features.Location.Commands.UpdateCountry;
using Ekip.Application.Features.Location.Commands.UpdateProvince;
using Ekip.Application.Features.Location.Queries.FindNearestCity;
using Ekip.Application.Features.Location.Queries.GetActiveCountries;
using Ekip.Application.Features.Location.Queries.GetCitiesByProvince;
using Ekip.Application.Features.Location.Queries.GetCountryByIsoCode;
using Ekip.Application.Features.Location.Queries.GetProvincesByCountry;
using Ekip.Application.Features.Location.Queries.SearchCities;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace Ekip.Api.gRPC.Services;

public sealed class LocationGrpcService(ISender sender) : LocationGrpc.LocationGrpcBase
{
    public override async Task<GetActiveCountriesGrpcResponse> GetActiveCountries(
        GetActiveCountriesGrpcRequest request,
        ServerCallContext context)
    {
        var result = await sender.Send(new GetActiveCountriesQuery(), context.CancellationToken);
        var countries = result.GetValueOrThrowRpc();

        var response = new GetActiveCountriesGrpcResponse();
        foreach (var country in countries)
            response.Items.Add(MapCountry(country));

        return response;
    }

    public override async Task<CountryGrpcDto> GetCountryByIsoCode(
        GetCountryByIsoCodeGrpcRequest request,
        ServerCallContext context)
    {
        var result = await sender.Send(
            new GetCountryByIsoCodeQuery(request.IsoCode),
            context.CancellationToken);

        return MapCountry(result.GetValueOrThrowRpc());
    }

    public override async Task<GetProvincesByCountryGrpcResponse> GetProvincesByCountry(
        GetProvincesByCountryGrpcRequest request,
        ServerCallContext context)
    {
        var countryId = Guid.TryParse(request.CountryId, out var parsedCountryId)
            ? parsedCountryId
            : Guid.Empty;

        var result = await sender.Send(
            new GetProvincesByCountryQuery(countryId),
            context.CancellationToken);

        var provinces = result.GetValueOrThrowRpc();

        var response = new GetProvincesByCountryGrpcResponse();
        foreach (var province in provinces)
            response.Items.Add(MapProvince(province));

        return response;
    }

    public override async Task<GetCitiesByProvinceGrpcResponse> GetCitiesByProvince(
        GetCitiesByProvinceGrpcRequest request,
        ServerCallContext context)
    {
        var provinceId = Guid.TryParse(request.ProvinceId, out var parsedProvinceId)
            ? parsedProvinceId
            : Guid.Empty;

        var result = await sender.Send(
            new GetCitiesByProvinceQuery(provinceId),
            context.CancellationToken);

        var cities = result.GetValueOrThrowRpc();

        var response = new GetCitiesByProvinceGrpcResponse();
        foreach (var city in cities)
            response.Items.Add(MapCity(city));

        return response;
    }

    public override async Task<SearchCitiesGrpcResponse> SearchCities(
        SearchCitiesGrpcRequest request,
        ServerCallContext context)
    {
        var countryId = Guid.TryParse(request.CountryId, out var parsedCountryId)
            ? parsedCountryId
            : Guid.Empty;

        var query = new SearchCitiesQuery(
            CountryId: countryId,
            SearchTerm: request.HasSearchTerm ? request.SearchTerm : null,
            Cursor: request.HasCursor ? request.Cursor : null,
            PageSize: request.PageSize);

        var result = await sender.Send(query, context.CancellationToken);
        var page = result.GetValueOrThrowRpc();

        var response = new SearchCitiesGrpcResponse
        {
            HasMore = page.HasMore
        };

        if (page.NextCursor is not null)
            response.NextCursor = page.NextCursor;

        foreach (var item in page.Items)
        {
            response.Items.Add(new CitySearchItemGrpcDto
            {
                Id = item.Id.ToString("D"),
                CountryId = item.CountryId.ToString("D"),
                ProvinceId = item.ProvinceId.ToString("D"),
                ProvinceNativeName = item.ProvinceNativeName,
                ProvinceEnglishName = item.ProvinceEnglishName,
                NativeName = item.NativeName,
                EnglishName = item.EnglishName,
                Latitude = item.Latitude,
                Longitude = item.Longitude,
                DefaultZoomLevel = item.DefaultZoomLevel,
                DisplayOrder = item.DisplayOrder
            });
        }

        return response;
    }

    public override async Task<ResolvedLocationGrpcResponse> FindNearestCity(
        FindNearestCityGrpcRequest request,
        ServerCallContext context)
    {
        var query = new FindNearestCityQuery(
            Latitude: request.Latitude,
            Longitude: request.Longitude,
            MaxDistanceKm: request.HasMaxDistanceKm ? request.MaxDistanceKm : 100.0);

        var result = await sender.Send(query, context.CancellationToken);
        var resolved = result.GetValueOrThrowRpc();

        return new ResolvedLocationGrpcResponse
        {
            Country = MapCountry(resolved.Country),
            Province = MapProvince(resolved.Province),
            City = MapCity(resolved.City),
            DistanceMeters = resolved.DistanceMeters
        };
    }

    [Authorize(Policy = AdminAuthConstants.CommercialOrAbovePolicy)]
    public override async Task<CreateCountryGrpcResponse> CreateCountry(
        CreateCountryGrpcRequest request,
        ServerCallContext context)
    {
        var command = new CreateCountryCommand(
            NativeName: request.NativeName,
            EnglishName: request.EnglishName,
            IsoCode: request.IsoCode,
            PhonePrefix: request.PhonePrefix,
            CurrencyCode: request.CurrencyCode,
            DefaultTimeZoneId: request.DefaultTimeZoneId,
            DisplayOrder: request.DisplayOrder,
            IsActive: request.IsActive);

        var result = await sender.Send(command, context.CancellationToken);
        var countryId = result.GetValueOrThrowRpc();

        return new CreateCountryGrpcResponse { CountryId = countryId.ToString("D") };
    }

    [Authorize(Policy = AdminAuthConstants.CommercialOrAbovePolicy)]
    public override async Task<UpdateLocationGrpcResponse> UpdateCountry(
        UpdateCountryGrpcRequest request,
        ServerCallContext context)
    {
        var countryId = Guid.TryParse(request.CountryId, out var parsedCountryId)
            ? parsedCountryId
            : Guid.Empty;

        var patch = request.Patch ?? throw PatchMask.Invalid("Missing patch.");
        var mask = new PatchMask(request.UpdateMask,
            "native_name", "english_name", "iso_code", "phone_prefix", "currency_code", "default_time_zone_id", "display_order", "is_active");
        var command = new UpdateCountryCommand(
            CountryId: countryId,
            NativeName: mask.Read<string>("native_name", patch.HasNativeName, patch.NativeName),
            EnglishName: mask.Read<string>("english_name", patch.HasEnglishName, patch.EnglishName),
            IsoCode: mask.Read<string>("iso_code", patch.HasIsoCode, patch.IsoCode),
            PhonePrefix: mask.Read<string>("phone_prefix", patch.HasPhonePrefix, patch.PhonePrefix),
            CurrencyCode: mask.Read<string>("currency_code", patch.HasCurrencyCode, patch.CurrencyCode),
            DefaultTimeZoneId: mask.Read<string>("default_time_zone_id", patch.HasDefaultTimeZoneId, patch.DefaultTimeZoneId),
            DisplayOrder: mask.Read<int>("display_order", patch.HasDisplayOrder, patch.DisplayOrder),
            IsActive: mask.Read<bool>("is_active", patch.HasIsActive, patch.IsActive));
        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new UpdateLocationGrpcResponse { Success = true };
    }

    [Authorize(Policy = AdminAuthConstants.CommercialOrAbovePolicy)]
    public override async Task<CreateProvinceGrpcResponse> CreateProvince(
        CreateProvinceGrpcRequest request,
        ServerCallContext context)
    {
        var countryId = Guid.TryParse(request.CountryId, out var parsedCountryId)
            ? parsedCountryId
            : Guid.Empty;

        var command = new CreateProvinceCommand(
            CountryId: countryId,
            NativeName: request.NativeName,
            EnglishName: request.EnglishName,
            DisplayOrder: request.DisplayOrder,
            IsActive: request.IsActive);

        var result = await sender.Send(command, context.CancellationToken);
        var provinceId = result.GetValueOrThrowRpc();

        return new CreateProvinceGrpcResponse { ProvinceId = provinceId.ToString("D") };
    }

    [Authorize(Policy = AdminAuthConstants.CommercialOrAbovePolicy)]
    public override async Task<UpdateLocationGrpcResponse> UpdateProvince(
        UpdateProvinceGrpcRequest request,
        ServerCallContext context)
    {
        var provinceId = Guid.TryParse(request.ProvinceId, out var parsedProvinceId)
            ? parsedProvinceId
            : Guid.Empty;

        var patch = request.Patch ?? throw PatchMask.Invalid("Missing patch.");
        var mask = new PatchMask(request.UpdateMask,
            "native_name", "english_name", "display_order", "is_active");
        var command = new UpdateProvinceCommand(
            ProvinceId: provinceId,
            NativeName: mask.Read<string>("native_name", patch.HasNativeName, patch.NativeName),
            EnglishName: mask.Read<string>("english_name", patch.HasEnglishName, patch.EnglishName),
            DisplayOrder: mask.Read<int>("display_order", patch.HasDisplayOrder, patch.DisplayOrder),
            IsActive: mask.Read<bool>("is_active", patch.HasIsActive, patch.IsActive));
        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new UpdateLocationGrpcResponse { Success = true };
    }

    [Authorize(Policy = AdminAuthConstants.CommercialOrAbovePolicy)]
    public override async Task<CreateCityGrpcResponse> CreateCity(
        CreateCityGrpcRequest request,
        ServerCallContext context)
    {
        var countryId = Guid.TryParse(request.CountryId, out var parsedCountryId)
            ? parsedCountryId
            : Guid.Empty;

        var provinceId = Guid.TryParse(request.ProvinceId, out var parsedProvinceId)
            ? parsedProvinceId
            : Guid.Empty;

        var command = new CreateCityCommand(
            CountryId: countryId,
            ProvinceId: provinceId,
            NativeName: request.NativeName,
            EnglishName: request.EnglishName,
            Latitude: request.Latitude,
            Longitude: request.Longitude,
            DefaultZoomLevel: request.HasDefaultZoomLevel ? request.DefaultZoomLevel : 12.0,
            DisplayOrder: request.DisplayOrder,
            IsActive: request.IsActive);

        var result = await sender.Send(command, context.CancellationToken);
        var cityId = result.GetValueOrThrowRpc();

        return new CreateCityGrpcResponse { CityId = cityId.ToString("D") };
    }

    [Authorize(Policy = AdminAuthConstants.CommercialOrAbovePolicy)]
    public override async Task<UpdateLocationGrpcResponse> UpdateCity(
        UpdateCityGrpcRequest request,
        ServerCallContext context)
    {
        var cityId = Guid.TryParse(request.CityId, out var parsedCityId)
            ? parsedCityId
            : Guid.Empty;

        var patch = request.Patch ?? throw PatchMask.Invalid("Missing patch.");
        var mask = new PatchMask(request.UpdateMask,
            "native_name", "english_name", "latitude", "longitude", "default_zoom_level", "display_order", "is_active");
        var command = new UpdateCityCommand(
            CityId: cityId,
            NativeName: mask.Read<string>("native_name", patch.HasNativeName, patch.NativeName),
            EnglishName: mask.Read<string>("english_name", patch.HasEnglishName, patch.EnglishName),
            Latitude: mask.Read<double>("latitude", patch.HasLatitude, patch.Latitude),
            Longitude: mask.Read<double>("longitude", patch.HasLongitude, patch.Longitude),
            DefaultZoomLevel: mask.Read<double>("default_zoom_level", patch.HasDefaultZoomLevel, patch.DefaultZoomLevel),
            DisplayOrder: mask.Read<int>("display_order", patch.HasDisplayOrder, patch.DisplayOrder),
            IsActive: mask.Read<bool>("is_active", patch.HasIsActive, patch.IsActive));
        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new UpdateLocationGrpcResponse { Success = true };
    }

    private static CountryGrpcDto MapCountry(CountryDto dto) => new()
    {
        Id = dto.Id.ToString("D"),
        NativeName = dto.NativeName,
        EnglishName = dto.EnglishName,
        IsoCode = dto.IsoCode,
        PhonePrefix = dto.PhonePrefix,
        CurrencyCode = dto.CurrencyCode,
        DefaultTimeZoneId = dto.DefaultTimeZoneId,
        DisplayOrder = dto.DisplayOrder
    };

    private static ProvinceGrpcDto MapProvince(ProvinceDto dto) => new()
    {
        Id = dto.Id.ToString("D"),
        CountryId = dto.CountryId.ToString("D"),
        NativeName = dto.NativeName,
        EnglishName = dto.EnglishName,
        DisplayOrder = dto.DisplayOrder
    };

    private static CityGrpcDto MapCity(CityDto dto) => new()
    {
        Id = dto.Id.ToString("D"),
        CountryId = dto.CountryId.ToString("D"),
        ProvinceId = dto.ProvinceId.ToString("D"),
        NativeName = dto.NativeName,
        EnglishName = dto.EnglishName,
        Latitude = dto.Latitude,
        Longitude = dto.Longitude,
        DefaultZoomLevel = dto.DefaultZoomLevel,
        DisplayOrder = dto.DisplayOrder
    };
}