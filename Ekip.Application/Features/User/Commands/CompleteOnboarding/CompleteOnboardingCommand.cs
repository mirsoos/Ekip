using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Commands.CompleteOnboarding;

public sealed record CompleteOnboardingCommand(Guid UserId) : ICommand;

internal sealed class CompleteOnboardingCommandHandler(IUserRepository users, IUnitOfWork unit)
    : ICommandHandler<CompleteOnboardingCommand>
{
    public async Task<Result> Handle(CompleteOnboardingCommand request, CancellationToken ct)
    {
        var account = await users.GetAccountByIdAsync(request.UserId, ct);
        if (account is null) return UserErrors.UserNotFound;
        if (!account.HasCompletedTour)
        {
            account.CompleteTour();
            await unit.SaveChangesAsync(ct);
        }
        return Result.Success();
    }
}
