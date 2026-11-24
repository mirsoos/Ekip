using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;

namespace Ekip.Application.Features.User.Commands.RefreshToken;

public sealed record RefreshTokenCommand(
    string RefreshToken,
    string? IpAddress = null) : ICommand<AuthTokensDto>;