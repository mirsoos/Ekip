using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.AI;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.AI;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.AI.Queries.GetAiQuotaStatus;

internal sealed class GetAiQuotaStatusQueryHandler(
    IAiQueries aiQueries,
    ICacheService cacheService) : IQueryHandler<GetAiQuotaStatusQuery, AiQuotaStatusDto>
{
    private const int DefaultDailyQuota = 10;

    public async Task<Result<AiQuotaStatusDto>> Handle(
        GetAiQuotaStatusQuery request,
        CancellationToken cancellationToken)
    {
        var utcNow = DateTime.UtcNow;
        var quotaContext = await aiQueries.GetUserQuotaAndContextAsync(
            request.UserId,
            utcNow,
            DefaultDailyQuota,
            cancellationToken);

        var quotaKey = RedisSchemaKey.AiDailyQuota(request.UserId, DateOnly.FromDateTime(utcNow));
        var cachedCount = await cacheService.GetCounterAsync(quotaKey, cancellationToken);

        var usedToday = cachedCount.HasValue
            ? (int)cachedCount.Value
            : quotaContext.DbUsedToday;

        var remaining = Math.Max(0, quotaContext.DailyLimit - usedToday);
        var resetAtUtc = utcNow.Date.AddDays(1);

        return new AiQuotaStatusDto(
            UsedToday: usedToday,
            DailyLimit: quotaContext.DailyLimit,
            RemainingToday: remaining,
            ResetAtUtc: resetAtUtc);
    }
}