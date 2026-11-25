using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Configuration;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Configuration;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Configuration.Queries.GetPublicSettings;

internal sealed class GetPublicSettingsQueryHandler(
    ISystemSettingQueries settingQueries,
    ICacheService cacheService)
    : IQueryHandler<GetPublicSettingsQuery, IReadOnlyList<PublicSettingDto>>
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(30);

    public async Task<Result<IReadOnlyList<PublicSettingDto>>> Handle(
        GetPublicSettingsQuery request,
        CancellationToken cancellationToken)
    {
        var cacheKey = RedisSchemaKey.PublicSystemSettings();
        var cached = await cacheService.GetAsync<List<PublicSettingDto>>(cacheKey, cancellationToken);
        if (cached is not null)
            return Result.Success<IReadOnlyList<PublicSettingDto>>(cached);

        var settings = await settingQueries.GetPublicSettingsAsync(cancellationToken);
        await cacheService.SetAsync(cacheKey, settings, CacheTtl, cancellationToken);

        return Result.Success(settings);
    }
}