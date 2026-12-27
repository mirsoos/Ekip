using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Ekip;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Enums.EkipApplication;

namespace Ekip.Application.Interfaces.Queries.Ekip;

public interface IEkipQueries
{
    Task<EkipDetailsDto?> GetDetailsByIdAsync(
        Guid ekipId,
        Guid? viewerUserId,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResult<EkipFeedItemDto>> GetFeedAsync(
        Guid cityId,
        EkipCategory? category,
        double? viewerLatitude,
        double? viewerLongitude,
        double? radiusMeters,
        DateTime utcNow,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResult<UserEkipItemDto>> GetUserEkipsAsync(
        Guid targetUserId,
        Guid? viewerUserId,
        EkipRole? roleFilter,
        EkipLifecycleStatus? lifecycleStatusFilter,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<EkipMembersResultDto?> GetEkipMembersAsync(
        Guid ekipId,
        Guid viewerUserId,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<(bool EkipExists, bool IsHost, CursorPagedResult<EkipApplicationItemDto> Page)> GetEkipApplicationsAsync(
        Guid ekipId,
        Guid viewerUserId,
        EkipApplicationStatus? statusFilter,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResult<MyEkipApplicationItemDto>> GetMyEkipApplicationsAsync(
        Guid applicantUserId,
        EkipApplicationStatus? statusFilter,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);
}