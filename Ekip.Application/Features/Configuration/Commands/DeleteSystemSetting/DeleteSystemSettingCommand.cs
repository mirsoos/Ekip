using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Configuration.Commands.DeleteSystemSetting;

public sealed record DeleteSystemSettingCommand(
    Guid AdminId,
    string AdminIpAddress,
    string Key,
    string? Reason = null) : ICommand;