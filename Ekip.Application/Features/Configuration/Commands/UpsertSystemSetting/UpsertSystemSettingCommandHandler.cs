using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Admin;
using Ekip.Application.Interfaces.Repositories.Configuration;
using Ekip.Domain.Entities.Admin;
using Ekip.Domain.Entities.Configuration;
using Ekip.Domain.Enums.Admin;
using Ekip.Domain.Errors.Configuration;
using Ekip.Domain.Results;
using System.Text.Json;

namespace Ekip.Application.Features.Configuration.Commands.UpsertSystemSetting;

internal sealed class UpsertSystemSettingCommandHandler(
    ISystemSettingRepository settingRepository,
    IAdminRepository adminRepository,
    ICacheService cacheService,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<UpsertSystemSettingCommand, Guid>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(15);

    public async Task<Result<Guid>> Handle(
        UpsertSystemSettingCommand request,
        CancellationToken cancellationToken)
    {
        var lockKey = RedisSchemaKey.UpsertSystemSettingLock(request.Key);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return ConfigurationErrors.SettingUpdateInProgress;

        try
        {
            var result = await unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                var utcNow = timeProvider.GetUtcNow().UtcDateTime;
                var setting = await settingRepository.GetByKeyForUpdateAsync(request.Key, ct);

                string? oldValueJson = null;

                if (setting is null)
                {
                    var createResult = SystemSetting.Create(
                        request.Key,
                        request.ValueJson,
                        request.Description,
                        request.IsPublic,
                        request.AdminId,
                        utcNow);

                    if (createResult.IsFailure)
                        return createResult.Error;

                    setting = createResult.Value;
                    settingRepository.Add(setting);
                }
                else
                {
                    oldValueJson = JsonSerializer.Serialize(new
                    {
                        setting.Key,
                        setting.ValueJson,
                        setting.Description,
                        setting.IsPublic
                    });

                    var updateResult = setting.Update(
                        request.ValueJson,
                        request.Description,
                        request.IsPublic,
                        request.AdminId,
                        utcNow);

                    if (updateResult.IsFailure)
                        return updateResult.Error;
                }

                var newValueJson = JsonSerializer.Serialize(new
                {
                    setting.Key,
                    setting.ValueJson,
                    setting.Description,
                    setting.IsPublic
                });

                var auditResult = AdminAuditLog.Create(
                    adminId: request.AdminId,
                    actionType: AdminActionType.UpdateSetting,
                    targetEntity: nameof(SystemSetting),
                    targetId: setting.Id,
                    newValueJson: newValueJson,
                    adminIpAddress: request.AdminIpAddress,
                    utcNow: utcNow,
                    oldValueJson: oldValueJson);

                if (auditResult.IsFailure)
                    return auditResult.Error;

                adminRepository.AddAuditLog(auditResult.Value);
                await unitOfWork.SaveChangesAsync(ct);

                return Result.Success(setting.Id);
            }, cancellationToken);

            if (result.IsSuccess)
            {
                await cacheService.RemoveAsync(RedisSchemaKey.PublicSystemSettings(), cancellationToken);
                await cacheService.RemoveAsync(RedisSchemaKey.PublicSystemSetting(request.Key), cancellationToken);
            }

            return result;
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }
}