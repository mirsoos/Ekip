using Ekip.Application.DTOs.RateLimiting;

namespace Ekip.Application.Interfaces;

public interface IRateLimiterService
{
    Task<RateLimitResultDto> CheckAsync(
        string policyName,
        string subjectKey,
        int limit,
        int windowSeconds,
        int burst,
        CancellationToken cancellationToken = default);
}