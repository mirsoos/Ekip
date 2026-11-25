using Ekip.Application.Contracts;
using Ekip.Domain.Enums.Admin;

namespace Ekip.Application.Features.Admin.Commands.CreateAdminAccount;

public sealed record CreateAdminAccountCommand(
    Guid ActorAdminId,
    string ActorIpAddress,
    string UserName,
    string Email,
    string FirstName,
    string LastName,
    string Password,
    AdminRole Role,
    IReadOnlyList<string>? AllowedIps = null,
    IReadOnlyList<string>? Permissions = null) : ICommand<Guid>;