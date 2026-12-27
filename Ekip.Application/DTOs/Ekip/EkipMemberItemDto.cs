using Ekip.Domain.Enums.Ekip;

namespace Ekip.Application.DTOs.Ekip;
public sealed record EkipMemberItemDto(
    Guid MembershipId,
    Guid UserId,
    string Username,
    string FirstName,
    string LastName,
    Guid? AvatarAssetId,
    bool IsFaceVerified,
    bool IsNationalIdVerified,
    EkipRole Role,
    AttendanceStatus AttendanceStatus,
    DateTime JoinedAtUtc);