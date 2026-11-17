using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;
using Ekip.Domain.ValueObjects.User;

namespace Ekip.Application.Features.User.Commands.UpdateUserSocialLinks;

internal sealed class UpdateUserSocialLinksCommandHandler(
    IUserRepository userRepository,
    ICacheService cacheService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<UpdateUserSocialLinksCommand>
{
    public async Task<Result> Handle(
        UpdateUserSocialLinksCommand request,
        CancellationToken cancellationToken)
    {
        var profile = await userRepository.GetProfileByUserIdAsync(request.UserId, cancellationToken);
        if (profile is null)
            return UserErrors.ProfileNotFound;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var domainLinks = new List<SocialLink>(request.Links.Count);
        foreach (var link in request.Links)
        {
            var linkResult = SocialLink.Create(link.Platform, link.Url, utcNow);
            if (linkResult.IsFailure)
                return linkResult.Error;

            domainLinks.Add(linkResult.Value);
        }

        var replaceResult = profile.ReplaceSocialLinks(domainLinks);
        if (replaceResult.IsFailure)
            return replaceResult.Error;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cacheService.RemoveAsync(RedisSchemaKey.UserProfile(request.UserId), cancellationToken);

        return Result.Success();
    }
}