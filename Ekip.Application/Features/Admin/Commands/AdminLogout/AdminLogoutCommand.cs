using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Admin.Commands.AdminLogout;

public sealed record AdminLogoutCommand(
    Guid AdminId,
    Guid SessionId) : ICommand;