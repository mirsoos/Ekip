using System.Text.Json;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Admin;
using Ekip.Domain.Entities.Admin;
using Ekip.Domain.Enums.Admin;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Admin;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Admin.Commands.RevokeAllAdminSessions;

internal sealed class RevokeAllAdminSessionsCommandHandler(
    IAdminRepository adminRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<RevokeAllAdminSessionsCommand, int>
{
    public Task<Result<int>> Handle(
        RevokeAllAdminSessionsCommand request,
        CancellationToken cancellationToken)
    {
        return unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var targetAdmin = await adminRepository.GetByIdAsync(request.TargetAdminId, ct);
            if (targetAdmin is null)
                return Result<int>.Failure(AdminErrors.AccountNotFound);

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            var revokedCount = await adminRepository.RevokeAllActiveSessionsByAdminIdAsync(
                request.TargetAdminId,
                SessionRevokeReason.UserRevokedSession,
                utcNow,
                ct);

            var auditResult = AdminAuditLog.Create(
                adminId: request.ActorAdminId,
                actionType: AdminActionType.RevokeAdminSessions,
                targetEntity: nameof(AdminAccount),
                targetId: request.TargetAdminId,
                newValueJson: JsonSerializer.Serialize(new { RevokedSessionsCount = revokedCount }),
                adminIpAddress: request.ActorIpAddress,
                utcNow: utcNow,
                reason: request.Reason);

            if (auditResult.IsFailure)
                return auditResult.Error;

            adminRepository.AddAuditLog(auditResult.Value);
            await unitOfWork.SaveChangesAsync(ct);

            return Result.Success(revokedCount);
        }, cancellationToken);
    }
}