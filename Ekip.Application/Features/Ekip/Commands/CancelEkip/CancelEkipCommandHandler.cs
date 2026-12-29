using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Ekip;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Ekip.Commands.CancelEkip;

internal sealed class CancelEkipCommandHandler(
    IEkipRepository ekipRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<CancelEkipCommand>
{
    public async Task<Result> Handle(
        CancelEkipCommand request,
        CancellationToken cancellationToken)
    {
        return await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var ekip = await ekipRepository.GetForUpdateAsync(request.EkipId, ct);
            if (ekip is null)
                return EkipErrors.EkipNotFound;

            if (ekip.CreatorId != request.ActorUserId)
                return EkipErrors.UnauthorizedHostAction;

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;
            var cancelResult = ekip.Cancel(request.Reason, utcNow);
            if (cancelResult.IsFailure)
                return cancelResult.Error;

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);
    }
}