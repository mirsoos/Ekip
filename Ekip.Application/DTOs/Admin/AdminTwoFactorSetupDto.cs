namespace Ekip.Application.DTOs.Admin;
public sealed record AdminTwoFactorSetupDto(
    string TotpSecret,
    string OtpAuthUri);