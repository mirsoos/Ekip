using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;

namespace Ekip.Application.Interfaces.Queries.User;

public interface IUserDeviceSessionQueries
{
    Task<CursorPagedResult<UserDeviceSessionDto>> GetUserActiveSessionsAsync(
        Guid userId,
        DateTime utcNow,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> GetActivePushTokensAsync(
        Guid userId,
        DateTime utcNow,
        CancellationToken cancellationToken = default);
}