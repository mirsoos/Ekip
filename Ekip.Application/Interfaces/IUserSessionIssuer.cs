using Ekip.Application.DTOs.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Interfaces;

public interface IUserSessionIssuer
{
    Task<Result<AuthTokensDto>> IssueForExistingUserAsync(
        Guid userId,
        DeviceLoginContext device,
        Error lockBusyError,
        Func<DateTime, CancellationToken, Task<Result>>? beforeSessionMutation = null,
        CancellationToken cancellationToken = default);

    Result<AuthTokensDto> CreateInitialSession(
        Guid userId,
        DeviceLoginContext device,
        DateTime utcNow);
}