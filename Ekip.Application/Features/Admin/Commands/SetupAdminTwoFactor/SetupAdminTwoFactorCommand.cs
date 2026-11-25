using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Admin;

namespace Ekip.Application.Features.Admin.Commands.SetupAdminTwoFactor;

public sealed record SetupAdminTwoFactorCommand(Guid AdminId) : ICommand<AdminTwoFactorSetupDto>;