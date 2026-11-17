using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;
using Ekip.Domain.ValueObjects.User;

namespace Ekip.Application.Features.User.Commands.SetMoodWidget;

internal sealed class SetMoodWidgetCommandHandler(
    IUserRepository userRepository,
    ICacheService cacheService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<SetMoodWidgetCommand>
{
    public async Task<Result> Handle(
        SetMoodWidgetCommand request,
        CancellationToken cancellationToken)
    {
        var profile = await userRepository.GetProfileByUserIdAsync(request.UserId, cancellationToken);
        if (profile is null)
            return UserErrors.ProfileNotFound;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        if (request.ClearMood)
        {
            profile.SetMoodWidget(null);
        }
        else
        {
            var moodResult = MoodWidget.Create(
                moodEmoji: request.MoodEmoji,
                moodDescription: request.MoodDescription,
                moodColor: request.MoodColor,
                createdAtUtc: utcNow);

            if (moodResult.IsFailure)
                return moodResult.Error;

            profile.SetMoodWidget(moodResult.Value);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        await cacheService.RemoveAsync(RedisSchemaKey.UserProfile(request.UserId), cancellationToken);

        return Result.Success();
    }
}