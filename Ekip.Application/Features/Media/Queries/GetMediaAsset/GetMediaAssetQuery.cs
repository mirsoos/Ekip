using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Media;

namespace Ekip.Application.Features.Media.Queries.GetMediaAsset;

public sealed record GetMediaAssetQuery(
    Guid MediaAssetId,
    Guid? RequesterId,
    bool IsAdmin = false) : IQuery<MediaAssetDto>;