using Ekip.Application.DTOs.User;

namespace Ekip.Application.Interfaces;

public interface IOtpCodeGenerator
{
    OtpPolicySnapshot Policy { get; }

    string GenerateCode();
}