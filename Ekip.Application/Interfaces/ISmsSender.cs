using Ekip.Domain.Enums.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Interfaces;

public interface ISmsSender
{
    Task<Result> SendOtpAsync(
        string phoneNumber,
        string code,
        OtpPurpose purpose,
        CancellationToken cancellationToken = default);
}