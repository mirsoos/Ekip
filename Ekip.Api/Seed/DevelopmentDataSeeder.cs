using Ekip.Application.Caching;
using Ekip.Application.Interfaces;
using Ekip.Domain.Entities.Location;
using Ekip.Domain.ValueObjects.Ekip;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Api.Seed;

public static class DevelopmentDataSeeder
{
    public static async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
        var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
        var timeProvider = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var iran = await db.Countries.FirstOrDefaultAsync(c => c.IsoCode == "IR", cancellationToken);
        if (iran is null)
        {
            var iranResult = Country.Create(
                nativeName: "ایران",
                englishName: "Iran",
                isoCode: "IR",
                phonePrefix: "+98",
                currencyCode: "IRR",
                defaultTimeZoneId: "Asia/Tehran",
                utcNow: utcNow,
                displayOrder: 1,
                isActive: true);

            if (iranResult.IsFailure)
                throw new InvalidOperationException(iranResult.Error.Message);

            iran = iranResult.Value;
            db.Countries.Add(iran);
            await db.SaveChangesAsync(cancellationToken);
        }

        var citiesToSeed = new[]
        {
            ("تهران", "Tehran", "تهران", "Tehran", 35.6892, 51.3890, 1),
            ("فارس", "Fars", "شیراز", "Shiraz", 29.5918, 52.5837, 2),
            ("اصفهان", "Isfahan", "اصفهان", "Isfahan", 32.6546, 51.6680, 3),
            ("خراسان رضوی", "Razavi Khorasan", "مشهد", "Mashhad", 36.2605, 59.6168, 4),
            ("آذربایجان شرقی", "East Azerbaijan", "تبریز", "Tabriz", 38.0962, 46.2738, 5)
        };

        var anyAdded = false;

        foreach (var (provNative, provEnglish, cityNative, cityEnglish, lat, lon, order) in citiesToSeed)
        {
            var province = await db.Provinces.FirstOrDefaultAsync(
                p => p.CountryId == iran.Id && p.EnglishName == provEnglish,
                cancellationToken);

            if (province is null)
            {
                var provResult = Province.Create(iran.Id, provNative, provEnglish, utcNow, order, true);
                if (provResult.IsFailure)
                    throw new InvalidOperationException(provResult.Error.Message);

                province = provResult.Value;
                db.Provinces.Add(province);
                await db.SaveChangesAsync(cancellationToken);
                anyAdded = true;
            }

            var cityExists = await db.Cities.AnyAsync(
                c => c.ProvinceId == province.Id && c.EnglishName == cityEnglish,
                cancellationToken);

            if (!cityExists)
            {
                var pointResult = GeoLocation.Create(lat, lon);
                if (pointResult.IsFailure)
                    throw new InvalidOperationException(pointResult.Error.Message);

                var cityResult = City.Create(
                    iran.Id,
                    province.Id,
                    cityNative,
                    cityEnglish,
                    pointResult.Value,
                    utcNow,
                    defaultZoomLevel: 12.0,
                    displayOrder: order,
                    isActive: true);

                if (cityResult.IsFailure)
                    throw new InvalidOperationException(cityResult.Error.Message);

                db.Cities.Add(cityResult.Value);
                anyAdded = true;
            }
        }

        if (anyAdded)
        {
            await db.SaveChangesAsync(cancellationToken);
            await cache.RemoveAsync(RedisSchemaKey.ActiveCountries(), cancellationToken);
            await cache.RemoveAsync(RedisSchemaKey.CountryByIsoCode("IR"), cancellationToken);
            await cache.RemoveAsync(RedisSchemaKey.ActiveProvincesByCountry(iran.Id), cancellationToken);
        }
    }
}