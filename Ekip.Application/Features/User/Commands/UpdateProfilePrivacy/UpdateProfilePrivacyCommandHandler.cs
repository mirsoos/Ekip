using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Commands.UpdateProfilePrivacy;

internal sealed class UpdateProfilePrivacyCommandHandler(
    IUserRepository userRepository,
    ICacheService cacheService,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateProfilePrivacyCommand>
{
    public async Task<Result> Handle(
        UpdateProfilePrivacyCommand request,
        CancellationToken cancellationToken)
    {
        var result = await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var profile = await userRepository.GetProfileByUserIdAsync(request.UserId, ct);
            if (profile is null)
                return UserErrors.ProfileNotFound;

            profile.UpdatePrivacy(request.IsSearchable.ValueOr(profile.IsSearchable), request.ShowContacts.ValueOr(profile.ShowContacts), request.ShowLastSeen.ValueOr(profile.ShowLastSeen));
            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);

        if (result.IsSuccess)
            await cacheService.RemoveAsync(RedisSchemaKey.UserProfile(request.UserId), CancellationToken.None);

        return result;
    }
}