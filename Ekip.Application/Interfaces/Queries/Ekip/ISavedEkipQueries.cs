using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Ekip;

namespace Ekip.Application.Interfaces.Queries.Ekip;

public interface ISavedEkipQueries
{
    Task<CursorPagedResult<SavedEkipItemDto>> GetUserSavedEkipsAsync(
        Guid userId,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);
}