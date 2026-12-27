using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;
using Ekip.Domain.ValueObjects.User;

namespace Ekip.Application.Features.User.Commands.ChangeUsername;

internal sealed class ChangeUsernameCommandHandler(
    IUserRepository userRepository,
    ICacheService cacheService,
    IUnitOfWork unitOfWork) : ICommandHandler<ChangeUsernameCommand, string>
{
    public async Task<Result<string>> Handle(
        ChangeUsernameCommand request,
        CancellationToken cancellationToken)
    {
        var usernameResult = Username.Create(request.NewUsername);
        if (usernameResult.IsFailure)
            return usernameResult.Error;

        var newUsername = usernameResult.Value;

        var result = await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var account = await userRepository.GetAccountByIdForUpdateAsync(request.UserId, ct);
            if (account is null)
                return UserErrors.UserNotFound;

            if (Equals(account.Username, newUsername))
                return Result<string>.Success(newUsername.Value);

            if (await userRepository.IsUsernameTakenAsync(newUsername, ct))
                return UserErrors.UsernameAlreadyTaken;

            var updateResult = account.UpdateUsername(newUsername);
            if (updateResult.IsFailure)
                return updateResult.Error;

            await unitOfWork.SaveChangesAsync(ct);
            return Result<string>.Success(newUsername.Value);
        }, cancellationToken);

        if (result.IsSuccess)
            await cacheService.RemoveAsync(RedisSchemaKey.UserProfile(request.UserId), CancellationToken.None);

        return result;
    }
}