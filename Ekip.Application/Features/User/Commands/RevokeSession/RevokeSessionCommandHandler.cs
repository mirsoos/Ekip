using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Commands.RevokeSession;

internal sealed class RevokeSessionCommandHandler(
    IUserDeviceSessionRepository sessionRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<RevokeSessionCommand>
{
    public async Task<Result> Handle(
        RevokeSessionCommand request,
        CancellationToken cancellationToken)
    {
        var session = await sessionRepository.GetByIdAsync(request.SessionId, cancellationToken);
        if (session is null)
            return AuthErrors.SessionNotFound;

        if (session.UserId != request.UserId)
            return AuthErrors.SessionAccessDenied;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var revokeResult = session.Revoke(SessionRevokeReason.UserRevokedSession, utcNow);
        if (revokeResult.IsFailure)
            return revokeResult.Error;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}