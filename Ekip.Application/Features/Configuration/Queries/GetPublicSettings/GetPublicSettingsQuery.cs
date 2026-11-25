using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Configuration;

namespace Ekip.Application.Features.Configuration.Queries.GetPublicSettings;

public sealed record GetPublicSettingsQuery : IQuery<IReadOnlyList<PublicSettingDto>>;