namespace Ekip.Application.DTOs.User;
public sealed record ChangePasswordResultDto(
    int RevokedOtherSessionsCount);