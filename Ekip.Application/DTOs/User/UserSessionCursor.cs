namespace Ekip.Application.DTOs.User;
public readonly record struct UserSessionCursor(
    DateTime LastActiveAtUtc,
    Guid Id);