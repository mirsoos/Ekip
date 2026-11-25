using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Configuration;
using Ekip.Application.Interfaces.Queries.Configuration;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Configuration.Queries.GetAllSettings;

internal sealed class GetAllSettingsQueryHandler(ISystemSettingQueries settingQueries)
    : IQueryHandler<GetAllSettingsQuery, CursorPagedResult<SystemSettingDto>>
{
    public async Task<Result<CursorPagedResult<SystemSettingDto>>> Handle(
        GetAllSettingsQuery request,
        CancellationToken cancellationToken)
    {
        var page = await settingQueries.GetAllSettingsAsync(
            request.KeyPrefix,
            request.IsPublic,
            request.Cursor,
            request.PageSize,
            cancellationToken);

        return page;
    }
}