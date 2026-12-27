using Ekip.Application.Contracts;

namespace Ekip.Application.Features.User.Commands.UpdateProfilePrivacy;

public sealed record UpdateProfilePrivacyCommand(
    Guid UserId,
    PatchField<bool> IsSearchable,
    PatchField<bool> ShowContacts,
    PatchField<bool> ShowLastSeen) : ICommand;