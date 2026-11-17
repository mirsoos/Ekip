using Ekip.Application.Contracts;
using Ekip.Domain.Enums.User;

namespace Ekip.Application.Features.User.Commands.UpdateProfileDetails;

public sealed record UpdateProfileDetailsCommand(
    Guid UserId,
    string FirstName,
    string LastName,
    string? Bio = null,
    string? JobTitle = null,
    Guid? CityId = null,
    PersonalMbtiTypes? MbtiTypes = null) : ICommand;