namespace Ekip.Application.DTOs.User;
public sealed record SearchUserItemDto(
    Guid UserId,
    string Username,
    string FirstName,
    string LastName,
    Guid? AvatarAssetId,
    bool IsFaceVerified,
    bool IsNationalIdVerified,
    int CurrentLevel);