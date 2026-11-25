using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Admin;

namespace Ekip.Application.Features.Admin.Commands.AdminRefreshToken;

public sealed record AdminRefreshTokenCommand(
    string RefreshToken,
    string IpAddress) : ICommand<AdminAuthTokensDto>;