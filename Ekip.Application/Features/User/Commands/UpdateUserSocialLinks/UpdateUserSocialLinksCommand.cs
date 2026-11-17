using Ekip.Application.Contracts;

namespace Ekip.Application.Features.User.Commands.UpdateUserSocialLinks;

public sealed record SocialLinkInput(string Platform, string Url);

public sealed record UpdateUserSocialLinksCommand(
    Guid UserId,
    IReadOnlyCollection<SocialLinkInput> Links) : ICommand;