using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Configuration;

namespace Ekip.Application.Interfaces.Queries.Configuration;

public interface ISystemSettingQueries
{
    Task<IReadOnlyList<PublicSettingDto>> GetPublicSettingsAsync(
        CancellationToken cancellationToken = default);

    Task<PublicSettingDto?> GetPublicSettingByKeyAsync(
        string key,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResult<SystemSettingDto>> GetAllSettingsAsync(
        string? keyPrefix,
        bool? isPublic,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);
}