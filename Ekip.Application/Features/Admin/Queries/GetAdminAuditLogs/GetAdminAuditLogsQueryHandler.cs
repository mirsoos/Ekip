using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Admin;
using Ekip.Application.Interfaces.Queries.Admin;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Admin.Queries.GetAdminAuditLogs;

internal sealed class GetAdminAuditLogsQueryHandler(IAdminQueries adminQueries)
    : IQueryHandler<GetAdminAuditLogsQuery, CursorPagedResult<AdminAuditLogItemDto>>
{
    public async Task<Result<CursorPagedResult<AdminAuditLogItemDto>>> Handle(
        GetAdminAuditLogsQuery request,
        CancellationToken cancellationToken)
    {
        var page = await adminQueries.GetAuditLogsAsync(
            request.AdminId,
            request.ActionType,
            request.TargetEntity,
            request.Cursor,
            request.PageSize,
            cancellationToken);

        return page;
    }
}