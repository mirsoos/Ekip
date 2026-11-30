using Ekip.Domain.Enums.Media;

namespace Ekip.Application.DTOs.Media;
public sealed record MediaAssetDto(
    Guid Id,
    Guid UploaderId,
    MediaUsageContext UsageContext,
    string StorageKey,
    MediaModerationStatus ModerationStatus,
    decimal? NsfwProbability,
    string? Error,
    DateTime? ScannedAtUtc,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    string? PublicUrl = null);