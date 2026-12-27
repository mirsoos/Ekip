using Ekip.Application.Contracts;
using Ekip.Domain.Enums.User;

namespace Ekip.Application.Features.User.Commands.UpdateProfileDetails;

public sealed record UpdateProfileDetailsCommand(
    Guid UserId,
    PatchField<string> FirstName,
    PatchField<string> LastName,
    PatchField<string?> Bio = default,
    PatchField<string?> JobTitle = default,
    PatchField<Guid?> CityId = default,
    PatchField<PersonalMbtiTypes?> MbtiTypes = default,
    PatchField<DateOnly> BirthDate = default,
    PatchField<Gender> UserGender = default) : ICommand;