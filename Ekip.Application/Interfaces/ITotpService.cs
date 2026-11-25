namespace Ekip.Application.Interfaces;

public interface ITotpService
{
    string GenerateSecret();

    string BuildOtpAuthUri(string issuer, string accountEmail, string secret);

    string ComputeCode(string secret, DateTime utcNow);

    bool VerifyCode(string secret, string code, DateTime utcNow);
}