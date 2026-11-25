using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Configuration;

namespace Ekip.Application.Features.Configuration.Queries.GetPublicSettingByKey;

public sealed record GetPublicSettingByKeyQuery(string Key) : IQuery<PublicSettingDto>;