using Ekip.Domain.Enums.Admin;

namespace Ekip.Application.DTOs.Admin;
public sealed record AdminAccountDto(
    Guid AdminId,
    string UserName,
    string Email,
    string FirstName,
    string LastName,
    AdminRole Role,
    bool IsTwoFactorActivated,
    bool IsActive,
    DateTime? LastLoginAtUtc,
    IReadOnlyList<string> AllowedIps,
    IReadOnlyList<string> Permissions,
    DateTime CreatedAtUtc);