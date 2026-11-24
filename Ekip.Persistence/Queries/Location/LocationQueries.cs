using Dapper;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Location;
using Ekip.Application.Helpers;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Location;

namespace Ekip.Persistence.Queries.Location;

internal sealed class LocationQueries(ISqlConnectionFactory connectionFactory) : ILocationQueries
{
    private const string GetActiveCountriesSql = """
        SELECT
            id AS Id,
            native_name AS NativeName,
            english_name AS EnglishName,
            iso_code AS IsoCode,
            phone_prefix AS PhonePrefix,
            currency_code AS CurrencyCode,
            default_time_zone_id AS DefaultTimeZoneId,
            display_order AS DisplayOrder
        FROM country
        WHERE is_active = TRUE
        ORDER BY display_order ASC, english_name ASC, id ASC;
        """;

    private const string GetActiveCountryByIsoCodeSql = """
        SELECT
            id AS Id,
            native_name AS NativeName,
            english_name AS EnglishName,
            iso_code AS IsoCode,
            phone_prefix AS PhonePrefix,
            currency_code AS CurrencyCode,
            default_time_zone_id AS DefaultTimeZoneId,
            display_order AS DisplayOrder
        FROM country
        WHERE iso_code = @IsoCode
          AND is_active = TRUE
        LIMIT 1;
        """;

    private const string GetActiveProvincesByCountrySql = """
        SELECT
            p.id AS Id,
            p.country_id AS CountryId,
            p.native_name AS NativeName,
            p.english_name AS EnglishName,
            p.display_order AS DisplayOrder
        FROM province p
        INNER JOIN country co ON co.id = p.country_id
        WHERE p.country_id = @CountryId
          AND co.is_active = TRUE
          AND p.is_active = TRUE
        ORDER BY p.display_order ASC, p.english_name ASC, p.id ASC;
        """;

    private const string GetActiveCitiesByProvinceSql = """
        SELECT
            c.id AS Id,
            c.country_id AS CountryId,
            c.province_id AS ProvinceId,
            c.native_name AS NativeName,
            c.english_name AS EnglishName,
            ST_Y(c.center_point::geometry) AS Latitude,
            ST_X(c.center_point::geometry) AS Longitude,
            c.default_zoom_level AS DefaultZoomLevel,
            c.display_order AS DisplayOrder
        FROM city c
        INNER JOIN province p ON p.id = c.province_id
        INNER JOIN country co ON co.id = c.country_id
        WHERE c.province_id = @ProvinceId
          AND co.is_active = TRUE
          AND p.is_active = TRUE
          AND c.is_active = TRUE
        ORDER BY c.display_order ASC, c.english_name ASC, c.id ASC;
        """;

    private const string SearchCitiesBaseSql = """
        SELECT
            c.id AS Id,
            c.country_id AS CountryId,
            c.province_id AS ProvinceId,
            p.native_name AS ProvinceNativeName,
            p.english_name AS ProvinceEnglishName,
            c.native_name AS NativeName,
            c.english_name AS EnglishName,
            ST_Y(c.center_point::geometry) AS Latitude,
            ST_X(c.center_point::geometry) AS Longitude,
            c.default_zoom_level AS DefaultZoomLevel,
            c.display_order AS DisplayOrder
        FROM city c
        INNER JOIN province p ON p.id = c.province_id
        INNER JOIN country co ON co.id = c.country_id
        WHERE c.country_id = @CountryId
          AND co.is_active = TRUE
          AND p.is_active = TRUE
          AND c.is_active = TRUE
        """;

    private const string SearchCitiesOrderLimitSql = """

        ORDER BY c.display_order ASC, c.id ASC
        LIMIT @FetchLimit;
        """;

    private const string SearchCitiesNoTermFirstPageSql =
        SearchCitiesBaseSql + SearchCitiesOrderLimitSql;

    private const string SearchCitiesNoTermNextPageSql =
        SearchCitiesBaseSql + "\n  AND (c.display_order, c.id) > (@CursorDisplayOrder, @CursorId)" + SearchCitiesOrderLimitSql;

    private const string SearchCitiesWithTermFirstPageSql =
        SearchCitiesBaseSql + "\n  AND (c.native_name ILIKE @SearchPattern ESCAPE '\\' OR c.english_name ILIKE @SearchPattern ESCAPE '\\')" + SearchCitiesOrderLimitSql;

    private const string SearchCitiesWithTermNextPageSql =
        SearchCitiesBaseSql + "\n  AND (c.native_name ILIKE @SearchPattern ESCAPE '\\' OR c.english_name ILIKE @SearchPattern ESCAPE '\\')\n  AND (c.display_order, c.id) > (@CursorDisplayOrder, @CursorId)" + SearchCitiesOrderLimitSql;

    private const string FindNearestActiveCitySql = """
        SELECT
            co.id AS CountryId,
            co.native_name AS CountryNativeName,
            co.english_name AS CountryEnglishName,
            co.iso_code AS CountryIsoCode,
            co.phone_prefix AS CountryPhonePrefix,
            co.currency_code AS CountryCurrencyCode,
            co.default_time_zone_id AS CountryDefaultTimeZoneId,
            co.display_order AS CountryDisplayOrder,
            p.id AS ProvinceId,
            p.native_name AS ProvinceNativeName,
            p.english_name AS ProvinceEnglishName,
            p.display_order AS ProvinceDisplayOrder,
            c.id AS CityId,
            c.native_name AS CityNativeName,
            c.english_name AS CityEnglishName,
            ST_Y(c.center_point::geometry) AS CityLatitude,
            ST_X(c.center_point::geometry) AS CityLongitude,
            c.default_zoom_level AS CityDefaultZoomLevel,
            c.display_order AS CityDisplayOrder,
            ST_Distance(
                c.center_point,
                ST_SetSRID(ST_MakePoint(@Longitude, @Latitude), 4326)::geography
            ) AS DistanceMeters
        FROM city c
        INNER JOIN province p ON p.id = c.province_id
        INNER JOIN country co ON co.id = c.country_id
        WHERE co.is_active = TRUE
          AND p.is_active = TRUE
          AND c.is_active = TRUE
          AND ST_DWithin(
              c.center_point,
              ST_SetSRID(ST_MakePoint(@Longitude, @Latitude), 4326)::geography,
              @MaxDistanceMeters)
        ORDER BY c.center_point <-> ST_SetSRID(ST_MakePoint(@Longitude, @Latitude), 4326)::geography
        LIMIT 1;
        """;

    public async Task<IReadOnlyList<CountryDto>> GetActiveCountriesAsync(
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(GetActiveCountriesSql, cancellationToken: cancellationToken);
        var rows = await connection.QueryAsync<CountryDto>(command);

        return rows.AsList();
    }

    public async Task<CountryDto?> GetActiveCountryByIsoCodeAsync(
        string isoCode,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            GetActiveCountryByIsoCodeSql,
            new { IsoCode = isoCode.Trim().ToUpperInvariant() },
            cancellationToken: cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<CountryDto>(command);
    }

    public async Task<IReadOnlyList<ProvinceDto>> GetActiveProvincesByCountryAsync(
        Guid countryId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            GetActiveProvincesByCountrySql,
            new { CountryId = countryId },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<ProvinceDto>(command);
        return rows.AsList();
    }

    public async Task<IReadOnlyList<CityDto>> GetActiveCitiesByProvinceAsync(
        Guid provinceId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            GetActiveCitiesByProvinceSql,
            new { ProvinceId = provinceId },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<CityDto>(command);
        return rows.AsList();
    }

    public async Task<CursorPagedResult<CitySearchItemDto>> SearchActiveCitiesInCountryAsync(
        Guid countryId,
        string? searchTerm,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!CursorCodec.TryDecodeComposite<CitySearchCursor>(cursor, out var cursorValue))
            return CursorPagedResult<CitySearchItemDto>.Empty;

        var hasTerm = !string.IsNullOrWhiteSpace(searchTerm);
        string? searchPattern = null;

        if (hasTerm)
        {
            var escaped = searchTerm!.Trim()
                .Replace(@"\", @"\\", StringComparison.Ordinal)
                .Replace("%", @"\%", StringComparison.Ordinal)
                .Replace("_", @"\_", StringComparison.Ordinal);

            searchPattern = $"%{escaped}%";
        }

        var sql = (hasTerm, cursorValue.HasValue) switch
        {
            (false, false) => SearchCitiesNoTermFirstPageSql,
            (false, true) => SearchCitiesNoTermNextPageSql,
            (true, false) => SearchCitiesWithTermFirstPageSql,
            (true, true) => SearchCitiesWithTermNextPageSql
        };

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            sql,
            new
            {
                CountryId = countryId,
                SearchPattern = searchPattern,
                CursorDisplayOrder = cursorValue?.DisplayOrder ?? 0,
                CursorId = cursorValue?.Id ?? Guid.Empty,
                FetchLimit = pageSize + 1
            },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<CitySearchItemDto>(command);
        var items = rows.AsList();

        return CursorPagedResult<CitySearchItemDto>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeComposite(new CitySearchCursor(item.DisplayOrder, item.Id)));
    }

    public async Task<ResolvedLocationDto?> FindNearestActiveCityAsync(
        double latitude,
        double longitude,
        double maxDistanceKm,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            FindNearestActiveCitySql,
            new
            {
                Latitude = latitude,
                Longitude = longitude,
                MaxDistanceMeters = maxDistanceKm * 1000.0
            },
            cancellationToken: cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<NearestCityRow>(command);
        if (row is null)
            return null;

        return new ResolvedLocationDto(
            Country: new CountryDto(
                row.CountryId,
                row.CountryNativeName,
                row.CountryEnglishName,
                row.CountryIsoCode,
                row.CountryPhonePrefix,
                row.CountryCurrencyCode,
                row.CountryDefaultTimeZoneId,
                row.CountryDisplayOrder),
            Province: new ProvinceDto(
                row.ProvinceId,
                row.CountryId,
                row.ProvinceNativeName,
                row.ProvinceEnglishName,
                row.ProvinceDisplayOrder),
            City: new CityDto(
                row.CityId,
                row.CountryId,
                row.ProvinceId,
                row.CityNativeName,
                row.CityEnglishName,
                row.CityLatitude,
                row.CityLongitude,
                row.CityDefaultZoomLevel,
                row.CityDisplayOrder),
            DistanceMeters: row.DistanceMeters);
    }

    private sealed class NearestCityRow
    {
        public Guid CountryId { get; init; }
        public string CountryNativeName { get; init; } = null!;
        public string CountryEnglishName { get; init; } = null!;
        public string CountryIsoCode { get; init; } = null!;
        public string CountryPhonePrefix { get; init; } = null!;
        public string CountryCurrencyCode { get; init; } = null!;
        public string CountryDefaultTimeZoneId { get; init; } = null!;
        public int CountryDisplayOrder { get; init; }

        public Guid ProvinceId { get; init; }
        public string ProvinceNativeName { get; init; } = null!;
        public string ProvinceEnglishName { get; init; } = null!;
        public int ProvinceDisplayOrder { get; init; }

        public Guid CityId { get; init; }
        public string CityNativeName { get; init; } = null!;
        public string CityEnglishName { get; init; } = null!;
        public double CityLatitude { get; init; }
        public double CityLongitude { get; init; }
        public double CityDefaultZoomLevel { get; init; }
        public int CityDisplayOrder { get; init; }

        public double DistanceMeters { get; init; }
    }
}