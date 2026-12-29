using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Commands.CompleteOnboardingTour;

internal sealed class CompleteOnboardingTourCommandHandler(
    IUserRepository userRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<CompleteOnboardingTourCommand>
{
    public async Task<Result> Handle(
        CompleteOnboardingTourCommand request,
        CancellationToken cancellationToken)
    {
        return await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var account = await userRepository.GetAccountByIdForUpdateAsync(request.UserId, ct);
            if (account is null)
                return UserErrors.UserNotFound;

            account.CompleteTour();
            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);
    }
}