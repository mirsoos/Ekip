using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Admin;
using Ekip.Domain.Enums.Admin;

namespace Ekip.Application.Interfaces.Queries.Admin;

public interface IAdminQueries
{
    Task<AdminAccountDto?> GetAdminByIdAsync(
        Guid adminId,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResult<AdminAuditLogItemDto>> GetAuditLogsAsync(
        Guid? adminId,
        AdminActionType? actionType,
        string? targetEntity,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);
}