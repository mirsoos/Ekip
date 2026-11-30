using System.Text.Json;
using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Admin;
using Ekip.Application.Interfaces.Repositories.Media;
using Ekip.Domain.Entities.Admin;
using Ekip.Domain.Entities.Media;
using Ekip.Domain.Enums.Admin;
using Ekip.Domain.Errors.Media;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Media.Commands.ModerateMediaByAdmin;

internal sealed class ModerateMediaByAdminCommandHandler(
    IMediaRepository mediaRepository,
    IAdminRepository adminRepository,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<ModerateMediaByAdminCommand>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(30);

    public async Task<Result> Handle(
        ModerateMediaByAdminCommand request,
        CancellationToken cancellationToken)
    {
        var lockKey = RedisSchemaKey.ModerateMediaLock(request.MediaAssetId);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return MediaErrors.ModerationInProgress;

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                var mediaAsset = await mediaRepository.GetByIdForUpdateAsync(request.MediaAssetId, ct);
                if (mediaAsset is null)
                    return Result.Failure(MediaErrors.NotFound);

                var oldStatus = mediaAsset.ModerationStatus;
                var oldError = mediaAsset.Error;
                var utcNow = timeProvider.GetUtcNow().UtcDateTime;

                var moderationResult = mediaAsset.ModerateByAdmin(request.Approve, request.Reason, utcNow);
                if (moderationResult.IsFailure)
                    return moderationResult;

                var actionType = request.Approve
                    ? AdminActionType.ApproveMedia
                    : AdminActionType.RejectMedia;

                var auditResult = AdminAuditLog.Create(
                    adminId: request.ActorAdminId,
                    actionType: actionType,
                    targetEntity: nameof(MediaAsset),
                    targetId: mediaAsset.Id,
                    newValueJson: JsonSerializer.Serialize(new
                    {
                        ModerationStatus = mediaAsset.ModerationStatus.ToString(),
                        Error = mediaAsset.Error
                    }),
                    adminIpAddress: request.ActorIpAddress,
                    utcNow: utcNow,
                    oldValueJson: JsonSerializer.Serialize(new
                    {
                        ModerationStatus = oldStatus.ToString(),
                        Error = oldError
                    }),
                    reason: request.Reason);

                if (auditResult.IsFailure)
                    return auditResult.Error;

                adminRepository.AddAuditLog(auditResult.Value);
                await unitOfWork.SaveChangesAsync(ct);

                return Result.Success();
            }, cancellationToken);
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }
}