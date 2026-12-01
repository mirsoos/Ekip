using Ekip.Application.Contracts;
using Ekip.Domain.Enums.User;

namespace Ekip.Application.Features.User.Commands.UnlinkOAuthProvider;

public sealed record UnlinkOAuthProviderCommand(
    Guid UserId,
    OAuthProvider Provider) : ICommand;