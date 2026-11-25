using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Configuration;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Configuration;
using Ekip.Domain.Errors.Configuration;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Configuration.Queries.GetPublicSettingByKey;

internal sealed class GetPublicSettingByKeyQueryHandler(
    ISystemSettingQueries settingQueries,
    ICacheService cacheService) : IQueryHandler<GetPublicSettingByKeyQuery, PublicSettingDto>
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(30);

    public async Task<Result<PublicSettingDto>> Handle(
        GetPublicSettingByKeyQuery request,
        CancellationToken cancellationToken)
    {
        var cacheKey = RedisSchemaKey.PublicSystemSetting(request.Key);
        var cached = await cacheService.GetAsync<PublicSettingDto>(cacheKey, cancellationToken);
        if (cached is not null)
            return cached;

        var setting = await settingQueries.GetPublicSettingByKeyAsync(request.Key, cancellationToken);
        if (setting is null)
            return ConfigurationErrors.SettingNotFound;

        await cacheService.SetAsync(cacheKey, setting, CacheTtl, cancellationToken);
        return setting;
    }
}