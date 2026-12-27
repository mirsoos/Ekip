using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Location.Commands.UpdateProvince;

public sealed record UpdateProvinceCommand(
    Guid ProvinceId,
    PatchField<string> NativeName,
    PatchField<string> EnglishName,
    PatchField<int> DisplayOrder,
    PatchField<bool> IsActive) : ICommand;