using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Location.Commands.UpdateProvince;

public sealed record UpdateProvinceCommand(
    Guid ProvinceId,
    string NativeName,
    string EnglishName,
    int DisplayOrder,
    bool IsActive) : ICommand;