using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Admin;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Admin;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Admin.Commands.AdminLogout;

internal sealed class AdminLogoutCommandHandler(
    IAdminRepository adminRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<AdminLogoutCommand>
{
    public async Task<Result> Handle(
        AdminLogoutCommand request,
        CancellationToken cancellationToken)
    {
        var session = await adminRepository.GetSessionByIdAsync(request.SessionId, cancellationToken);
        if (session is null)
            return AdminErrors.SessionNotFound;

        if (session.AdminId != request.AdminId)
            return AdminErrors.SessionAccessDenied;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var revokeResult = session.Revoke(SessionRevokeReason.UserLogout, utcNow);
        if (revokeResult.IsFailure)
            return revokeResult.Error;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}