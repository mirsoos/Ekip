using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Admin.Commands.ActivateAdminTwoFactor;

public sealed record ActivateAdminTwoFactorCommand(
    Guid AdminId,
    string TotpCode) : ICommand;