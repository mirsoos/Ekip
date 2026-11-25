using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Configuration;

namespace Ekip.Application.Features.Configuration.Queries.GetAllSettings;

public sealed record GetAllSettingsQuery(
    string? KeyPrefix = null,
    bool? IsPublic = null,
    string? Cursor = null,
    int PageSize = 20) : IQuery<CursorPagedResult<SystemSettingDto>>;