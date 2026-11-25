using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Configuration.Commands.UpsertSystemSetting;

public sealed record UpsertSystemSettingCommand(
    Guid AdminId,
    string AdminIpAddress,
    string Key,
    string ValueJson,
    string Description,
    bool IsPublic) : ICommand<Guid>;