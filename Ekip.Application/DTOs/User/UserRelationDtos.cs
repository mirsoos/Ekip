namespace Ekip.Application.DTOs.User;

public sealed record FriendListItemDto(
    Guid RelationId,
    Guid UserId,
    string Username,
    string FirstName,
    string LastName,
    Guid? AvatarAssetId,
    bool IsFaceVerified,
    bool IsNationalIdVerified,
    DateTime FriendsSinceUtc);

public sealed record FriendRequestItemDto(
    Guid RelationId,
    Guid UserId,
    string Username,
    string FirstName,
    string LastName,
    Guid? AvatarAssetId,
    bool IsFaceVerified,
    bool IsNationalIdVerified,
    DateTime RequestedAtUtc);
