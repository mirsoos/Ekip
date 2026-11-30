using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Media;

namespace Ekip.Application.Features.Media.Queries.GetMediaReadUrl;

public sealed record GetMediaReadUrlQuery(
    Guid MediaAssetId,
    Guid? RequesterId,
    bool IsAdmin = false) : IQuery<MediaReadUrlDto>;