namespace Ekip.Application.DTOs.User;

public sealed record BlockedUserItemDto(
    Guid RelationId,
    Guid UserId,
    string Username,
    string FirstName,
    string LastName,
    Guid? AvatarAssetId,
    DateTime BlockedAtUtc);