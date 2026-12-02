namespace Ekip.Application.DTOs.User;
public sealed record VerifyRegisterOtpResultDto(
    string VerificationToken,
    DateTime ExpiresAtUtc);