using Ekip.Domain.Enums.User;

namespace Ekip.Application.DTOs.User;

public sealed record MyAccountOverviewDto(
    Guid UserId,
    string Username,
    string? Email,
    string? PhoneNumber,
    bool HasPassword,
    bool TwoFactorEnabled,
    bool IsFaceVerified,
    bool IsNationalIdVerified,
    bool HasCompletedTour,
    UserAccountStatus AccountStatus,
    DateTime CreatedAtUtc);