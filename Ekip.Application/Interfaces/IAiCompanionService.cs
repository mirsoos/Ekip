using Ekip.Application.DTOs.AI;
using Ekip.Domain.Results;

namespace Ekip.Application.Interfaces;

public interface IAiCompanionService
{
    Task<Result<AiCompanionReply>> GenerateReplyAsync(
        AiCompanionRequest request,
        CancellationToken cancellationToken = default);
}