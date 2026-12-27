using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.EkipApplication;
using Ekip.Domain.Errors.EkipApplication;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.EkipApplication.Commands.CancelEkipApplication;

internal sealed class CancelEkipApplicationCommandHandler(
    IEkipApplicationRepository applicationRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<CancelEkipApplicationCommand>
{
    public async Task<Result> Handle(
        CancelEkipApplicationCommand request,
        CancellationToken cancellationToken)
    {
        return await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var application = await applicationRepository.GetByIdAsync(request.ApplicationId, ct);
            if (application is null)
                return EkipApplicationErrors.ApplicationNotFound;

            if (application.ApplicantId != request.ApplicantUserId)
                return EkipApplicationErrors.UnauthorizedApplicantAction;

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;
            var cancelResult = application.Cancel(utcNow);
            if (cancelResult.IsFailure)
                return cancelResult.Error;

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);
    }
}