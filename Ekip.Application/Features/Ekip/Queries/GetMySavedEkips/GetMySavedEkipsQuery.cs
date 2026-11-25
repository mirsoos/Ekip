using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Ekip;

namespace Ekip.Application.Features.Ekip.Queries.GetMySavedEkips;

public sealed record GetMySavedEkipsQuery(
    Guid UserId,
    string? Cursor = null,
    int PageSize = 20) : IQuery<CursorPagedResult<SavedEkipItemDto>>;