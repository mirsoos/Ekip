using Ekip.Application.Contracts;
using Ekip.Domain.Enums.User;

namespace Ekip.Application.Features.User.Commands.LinkOAuthProvider;

public sealed record LinkOAuthProviderCommand(
    Guid UserId,
    OAuthProvider Provider,
    string IdToken) : ICommand;