using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Admin;

namespace Ekip.Application.Features.Admin.Commands.AdminLogin;

public sealed record AdminLoginCommand(
    string UserName,
    string Password,
    string IpAddress,
    string? TotpCode = null,
    string? UserAgent = null) : ICommand<AdminAuthTokensDto>;