using System.Text.Json;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Admin;
using Ekip.Domain.Entities.Admin;
using Ekip.Domain.Enums.Admin;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Admin;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Admin.Commands.DeactivateAdminAccount;

internal sealed class DeactivateAdminAccountCommandHandler(
    IAdminRepository adminRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<DeactivateAdminAccountCommand>
{
    public Task<Result> Handle(
        DeactivateAdminAccountCommand request,
        CancellationToken cancellationToken)
    {
        return unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            if (request.ActorAdminId == request.TargetAdminId)
                return Result.Failure(AdminErrors.CannotDeactivateSelf);

            var targetAdmin = await adminRepository.GetByIdForUpdateAsync(request.TargetAdminId, ct);
            if (targetAdmin is null)
                return Result.Failure(AdminErrors.AccountNotFound);

            if (!targetAdmin.IsActive)
                return Result.Success();

            var oldValueJson = JsonSerializer.Serialize(new { targetAdmin.IsActive });
            targetAdmin.Deactivate();

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            await adminRepository.RevokeAllActiveSessionsByAdminIdAsync(
                targetAdmin.Id,
                SessionRevokeReason.AdminBan,
                utcNow,
                ct);

            var auditResult = AdminAuditLog.Create(
                adminId: request.ActorAdminId,
                actionType: AdminActionType.DeactivateAdmin,
                targetEntity: nameof(AdminAccount),
                targetId: targetAdmin.Id,
                newValueJson: JsonSerializer.Serialize(new { targetAdmin.IsActive }),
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