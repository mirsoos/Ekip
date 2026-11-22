using Ekip.Application.DTOs.AI;
using Ekip.Domain.Results;

namespace Ekip.Application.Interfaces;

public interface IAiMemoryExtractionService
{
    Task<Result<AiMemoryExtractionResult>> ExtractPersonaAsync(
        AiMemoryExtractionRequest request,
        CancellationToken cancellationToken = default);
}