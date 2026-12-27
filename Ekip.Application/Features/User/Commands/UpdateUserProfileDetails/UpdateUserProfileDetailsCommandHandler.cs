using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Commands.UpdateProfileDetails;

internal sealed class UpdateProfileDetailsCommandHandler(
    IUserRepository userRepository,
    ICacheService cacheService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<UpdateProfileDetailsCommand>
{
    public async Task<Result> Handle(
        UpdateProfileDetailsCommand request,
        CancellationToken cancellationToken)
    {
        var profile = await userRepository.GetProfileByUserIdAsync(request.UserId, cancellationToken);
        if (profile is null)
            return UserErrors.ProfileNotFound;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var detailsResult = profile.UpdateDetails(
            firstName: request.FirstName.ValueOr(profile.FirstName),
            lastName: request.LastName.ValueOr(profile.LastName),
            bio: request.Bio.ValueOr(profile.Bio),
            jobTitle: request.JobTitle.ValueOr(profile.JobTitle),
            cityId: request.CityId.ValueOr(profile.CityId),
            mbtiTypes: request.MbtiTypes.ValueOr(profile.MbtiTypes),
            utcNow: utcNow,
            birthDate: request.BirthDate.IsSpecified ? request.BirthDate.Value : null,
            gender: request.UserGender.IsSpecified ? request.UserGender.Value : null);

        if (detailsResult.IsFailure)
            return detailsResult.Error;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cacheService.RemoveAsync(RedisSchemaKey.UserProfile(request.UserId), cancellationToken);

        return Result.Success();
    }
}