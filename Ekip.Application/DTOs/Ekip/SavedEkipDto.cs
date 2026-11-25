namespace Ekip.Application.DTOs.Ekip;

public sealed record SavedEkipItemDto(
    Guid BookmarkId,
    DateTime SavedAtUtc,
    EkipFeedItemDto Ekip);