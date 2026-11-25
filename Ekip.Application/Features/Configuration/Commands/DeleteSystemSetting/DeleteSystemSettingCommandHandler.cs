using System.Text.Json;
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

namespace Ekip.Application.Features.Configuration.Commands.DeleteSystemSetting;

internal sealed class DeleteSystemSettingCommandHandler(
    ISystemSettingRepository settingRepository,
    IAdminRepository adminRepository,
    ICacheService cacheService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<DeleteSystemSettingCommand>
{
    public async Task<Result> Handle(
        DeleteSystemSettingCommand request,
        CancellationToken cancellationToken)
    {
        var result = await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var setting = await settingRepository.GetByKeyForUpdateAsync(request.Key, ct);
            if (setting is null)
                return Result.Failure(ConfigurationErrors.SettingNotFound);

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            var oldValueJson = JsonSerializer.Serialize(new
            {
                setting.Key,
                setting.ValueJson,
                setting.Description,
                setting.IsPublic
            });

            settingRepository.Remove(setting);

            var auditResult = AdminAuditLog.Create(
                adminId: request.AdminId,
                actionType: AdminActionType.UpdateSetting,
                targetEntity: nameof(SystemSetting),
                targetId: setting.Id,
                newValueJson: JsonSerializer.Serialize(new { Deleted = true, setting.Key }),
                adminIpAddress: request.AdminIpAddress,
                utcNow: utcNow,
                oldValueJson: oldValueJson,
                reason: request.Reason);

            if (auditResult.IsFailure)
                return auditResult.Error;

            adminRepository.AddAuditLog(auditResult.Value);
            await unitOfWork.SaveChangesAsync(ct);

            return Result.Success();
        }, cancellationToken);

        if (result.IsSuccess)
        {
            await cacheService.RemoveAsync(RedisSchemaKey.PublicSystemSettings(), cancellationToken);
            await cacheService.RemoveAsync(RedisSchemaKey.PublicSystemSetting(request.Key), cancellationToken);
        }

        return result;
    }
}