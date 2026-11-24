using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Location.Commands.CreateProvince;

public sealed record CreateProvinceCommand(
    Guid CountryId,
    string NativeName,
    string EnglishName,
    int DisplayOrder = 0,
    bool IsActive = true) : ICommand<Guid>;