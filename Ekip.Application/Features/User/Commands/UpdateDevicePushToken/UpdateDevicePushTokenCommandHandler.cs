using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Commands.UpdateDevicePushToken;

internal sealed class UpdateDevicePushTokenCommandHandler(
    IUserDeviceSessionRepository sessionRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateDevicePushTokenCommand>
{
    public async Task<Result> Handle(
        UpdateDevicePushTokenCommand request,
        CancellationToken cancellationToken)
    {
        return await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var session = await sessionRepository.GetByIdAsync(request.SessionId, ct);
            if (session is null || session.UserId != request.UserId)
                return AuthErrors.SessionNotFound;

            var updateResult = session.UpdatePushToken(request.FcmPushToken);
            if (updateResult.IsFailure)
                return updateResult.Error;

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);
    }
}