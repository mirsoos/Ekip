namespace Ekip.Application.DTOs.Media;
public sealed record MediaReadUrlDto(
    Guid MediaAssetId,
    string ReadUrl,
    bool IsPublicUrl,
    DateTime? ExpiresAtUtc);