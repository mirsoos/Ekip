using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Media;
using Ekip.Domain.Enums.Media;

namespace Ekip.Application.Features.Media.Queries.GetPendingModerationMedia;

public sealed record GetPendingModerationMediaQuery(
    MediaModerationStatus? ModerationStatus = MediaModerationStatus.EscalatedToAdmin,
    string? Cursor = null,
    int PageSize = 20) : IQuery<CursorPagedResult<MediaAssetDto>>;