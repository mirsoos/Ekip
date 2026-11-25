using System.Text.Json;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Admin;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Entities.Admin;
using Ekip.Domain.Entities.User;
using Ekip.Domain.Enums.Admin;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Admin.Commands.ChangeUserAccountStatus;

internal sealed class ChangeUserAccountStatusCommandHandler(
    IUserRepository userRepository,
    IUserDeviceSessionRepository userSessionRepository,
    IAdminRepository adminRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<ChangeUserAccountStatusCommand>
{
    public Task<Result> Handle(
        ChangeUserAccountStatusCommand request,
        CancellationToken cancellationToken)
    {
        return unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var userAccount = await userRepository.GetAccountByIdAsync(request.TargetUserId, ct);
            if (userAccount is null)
                return Result.Failure(UserErrors.UserNotFound);

            var oldStatus = userAccount.AccountStatus;
            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            var statusResult = userAccount.ChangeStatus(request.NewStatus, utcNow);
            if (statusResult.IsFailure)
                return statusResult;

            if (request.NewStatus is UserAccountStatus.Banned or UserAccountStatus.Suspended)
            {
                await userSessionRepository.RevokeAllActiveByUserIdAsync(
                    userAccount.Id,
                    SessionRevokeReason.AdminBan,
                    utcNow,
                    ct);
            }

            var actionType = request.NewStatus == UserAccountStatus.Active
                ? AdminActionType.UnbanUser
                : AdminActionType.BanUser;

            var auditResult = AdminAuditLog.Create(
                adminId: request.ActorAdminId,
                actionType: actionType,
                targetEntity: nameof(UserAccount),
                targetId: userAccount.Id,
                newValueJson: JsonSerializer.Serialize(new { AccountStatus = request.NewStatus.ToString() }),
                adminIpAddress: request.ActorIpAddress,
                utcNow: utcNow,
                oldValueJson: JsonSerializer.Serialize(new { AccountStatus = oldStatus.ToString() }),
                reason: request.Reason);

            if (auditResult.IsFailure)
                return auditResult.Error;

            adminRepository.AddAuditLog(auditResult.Value);
            await unitOfWork.SaveChangesAsync(ct);

            return Result.Success();
        }, cancellationToken);
    }
}