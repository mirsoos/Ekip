using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Commands.UpdateUserInterests;

internal sealed class UpdateUserInterestsCommandHandler(
    IUserRepository userRepository,
    ICacheService cacheService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<UpdateUserInterestsCommand>
{
    public async Task<Result> Handle(
        UpdateUserInterestsCommand request,
        CancellationToken cancellationToken)
    {
        var profile = await userRepository.GetProfileByUserIdAsync(request.UserId, cancellationToken);
        if (profile is null)
            return UserErrors.ProfileNotFound;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var replaceResult = profile.ReplaceInterests(request.Interests, utcNow);
        if (replaceResult.IsFailure)
            return replaceResult.Error;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cacheService.RemoveAsync(RedisSchemaKey.UserProfile(request.UserId), cancellationToken);

        return Result.Success();
    }
}