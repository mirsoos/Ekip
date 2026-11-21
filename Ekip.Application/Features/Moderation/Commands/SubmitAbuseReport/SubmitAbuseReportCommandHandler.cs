using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Moderation;
using Ekip.Domain.Entities.Moderation;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Moderation.Commands.SubmitAbuseReport;

internal sealed class SubmitAbuseReportCommandHandler(
    IAbuseReportRepository abuseReportRepository,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<SubmitAbuseReportCommand, Guid>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan ResultCacheTtl = TimeSpan.FromMinutes(10);

    public async Task<Result<Guid>> Handle(
        SubmitAbuseReportCommand request,
        CancellationToken cancellationToken)
    {
        var cacheKey = RedisSchemaKey.SubmitAbuseReportIdempotency(request.ReporterId, request.IdempotencyKey);
        var cached = await idempotencyService.GetCachedResultAsync(cacheKey, cancellationToken);
        if (Guid.TryParseExact(cached, "D", out var existingReportId))
            return existingReportId;

        var lockKey = RedisSchemaKey.SubmitAbuseReportLock(request.ReporterId, request.IdempotencyKey);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return EkipErrors.CreationInProgress;

        try
        {
            var dbExistingId = await abuseReportRepository.GetIdByIdempotencyKeyAsync(
                request.ReporterId,
                request.IdempotencyKey,
                cancellationToken);

            if (dbExistingId.HasValue)
                return dbExistingId.Value;

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            var reportResult = AbuseReport.Submit(
                idempotencyKey: request.IdempotencyKey,
                reporterId: request.ReporterId,
                targetId: request.TargetId,
                targetType: request.TargetType,
                reason: request.Reason,
                utcNow: utcNow,
                description: request.Description,
                evidenceMediaAssetIds: request.EvidenceMediaAssetIds);

            if (reportResult.IsFailure)
                return reportResult.Error;

            var report = reportResult.Value;
            abuseReportRepository.Add(report);

            await unitOfWork.SaveChangesAsync(cancellationToken);

            await idempotencyService.SetCachedResultAsync(
                cacheKey,
                report.Id.ToString("D"),
                ResultCacheTtl,
                cancellationToken);

            return report.Id;
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }
}