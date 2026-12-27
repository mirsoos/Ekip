using Ekip.Application.Contracts;

namespace Ekip.Application.Features.User.Commands.UpdateProfilePrivacy;

public sealed record UpdateProfilePrivacyCommand(
    Guid UserId,
    bool IsSearchable,
    bool ShowContacts,
    bool ShowLastSeen) : ICommand;