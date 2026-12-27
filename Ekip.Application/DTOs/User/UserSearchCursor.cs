namespace Ekip.Application.DTOs.User;
public readonly record struct UserSearchCursor(
    string Username,
    Guid UserId);