using Ekip.Domain.Enums.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Interfaces;

public interface IEmailSender
{
    Task<Result> SendOtpAsync(
        string email,
        string code,
        OtpPurpose purpose,
        TimeSpan expiresIn,
        CancellationToken cancellationToken = default);
}