using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Admin;
using Ekip.Domain.Enums.Admin;

namespace Ekip.Application.Features.Admin.Queries.GetAdminAuditLogs;

public sealed record GetAdminAuditLogsQuery(
    Guid? AdminId = null,
    AdminActionType? ActionType = null,
    string? TargetEntity = null,
    string? Cursor = null,
    int PageSize = 20) : IQuery<CursorPagedResult<AdminAuditLogItemDto>>;