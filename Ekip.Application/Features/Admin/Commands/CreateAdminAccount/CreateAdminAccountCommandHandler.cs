using System.Text.Json;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Admin;
using Ekip.Domain.Entities.Admin;
using Ekip.Domain.Enums.Admin;
using Ekip.Domain.Errors.Admin;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Admin.Commands.CreateAdminAccount;

internal sealed class CreateAdminAccountCommandHandler(
    IAdminRepository adminRepository,
    IPasswordHasher passwordHasher,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<CreateAdminAccountCommand, Guid>
{
    public Task<Result<Guid>> Handle(
        CreateAdminAccountCommand request,
        CancellationToken cancellationToken)
    {
        return unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            if (await adminRepository.IsUserNameTakenAsync(request.UserName, ct))
                return Result<Guid>.Failure(AdminErrors.UsernameAlreadyExists);

            if (await adminRepository.IsEmailTakenAsync(request.Email, ct))
                return AdminErrors.EmailAlreadyExists;

            var passwordHash = await passwordHasher.HashAsync(request.Password, ct);
            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            var createResult = AdminAccount.Create(
                userName: request.UserName,
                email: request.Email,
                firstName: request.FirstName,
                lastName: request.LastName,
                passwordHash: passwordHash,
                role: request.Role,
                utcNow: utcNow,
                allowedIps: request.AllowedIps,
                permissions: request.Permissions);

            if (createResult.IsFailure)
                return createResult.Error;

            var newAdmin = createResult.Value;
            adminRepository.AddAdmin(newAdmin);

            var auditResult = AdminAuditLog.Create(
                adminId: request.ActorAdminId,
                actionType: AdminActionType.CreateAdmin,
                targetEntity: nameof(AdminAccount),
                targetId: newAdmin.Id,
                newValueJson: JsonSerializer.Serialize(new
                {
                    newAdmin.UserName,
                    newAdmin.Email,
                    Role = newAdmin.Role.ToString(),
                    newAdmin.AllowedIps,
                    newAdmin.Permissions
                }),
                adminIpAddress: request.ActorIpAddress,
                utcNow: utcNow);

            if (auditResult.IsFailure)
                return auditResult.Error;

            adminRepository.AddAuditLog(auditResult.Value);
            await unitOfWork.SaveChangesAsync(ct);

            return Result.Success(newAdmin.Id);
        }, cancellationToken);
    }
}