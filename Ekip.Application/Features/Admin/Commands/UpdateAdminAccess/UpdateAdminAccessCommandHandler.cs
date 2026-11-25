using System.Text.Json;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Admin;
using Ekip.Domain.Entities.Admin;
using Ekip.Domain.Enums.Admin;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Admin;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Admin.Commands.UpdateAdminAccess;

internal sealed class UpdateAdminAccessCommandHandler(
    IAdminRepository adminRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<UpdateAdminAccessCommand>
{
    public Task<Result> Handle(
        UpdateAdminAccessCommand request,
        CancellationToken cancellationToken)
    {
        return unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            if (request.ActorAdminId == request.TargetAdminId && !request.IsActive)
                return Result.Failure(AdminErrors.CannotDeactivateSelf);

            var targetAdmin = await adminRepository.GetByIdForUpdateAsync(request.TargetAdminId, ct);
            if (targetAdmin is null)
                return Result.Failure(AdminErrors.AccountNotFound);

            var oldValueJson = JsonSerializer.Serialize(new
            {
                Role = targetAdmin.Role.ToString(),
                targetAdmin.IsActive,
                AllowedIps = targetAdmin.AllowedIps.ToArray(),
                Permissions = targetAdmin.Permissions.ToArray()
            });

            var updateResult = targetAdmin.UpdateAccess(
                request.Role,
                request.AllowedIps,
                request.Permissions,
                request.IsActive);

            if (updateResult.IsFailure)
                return updateResult;

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            if (!request.IsActive)
            {
                await adminRepository.RevokeAllActiveSessionsByAdminIdAsync(
                    targetAdmin.Id,
                    SessionRevokeReason.AdminBan,
                    utcNow,
                    ct);
            }

            var newValueJson = JsonSerializer.Serialize(new
            {
                Role = targetAdmin.Role.ToString(),
                targetAdmin.IsActive,
                AllowedIps = targetAdmin.AllowedIps.ToArray(),
                Permissions = targetAdmin.Permissions.ToArray()
            });

            var auditResult = AdminAuditLog.Create(
                adminId: request.ActorAdminId,
                actionType: AdminActionType.UpdateAdmin,
                targetEntity: nameof(AdminAccount),
                targetId: targetAdmin.Id,
                newValueJson: newValueJson,
                adminIpAddress: request.ActorIpAddress,
                utcNow: utcNow,
                oldValueJson: oldValueJson,
                reason: request.Reason);

            if (auditResult.IsFailure)
                return auditResult.Error;

            adminRepository.AddAuditLog(auditResult.Value);
            await unitOfWork.SaveChangesAsync(ct);

            return Result.Success();
        }, cancellationToken);
    }
}