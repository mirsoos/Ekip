using Ekip.Application.DTOs.AI;
using Ekip.Domain.Results;

namespace Ekip.Application.Interfaces;

public interface IEmbeddingService
{
    string ActiveModel { get; }

    Task<Result<EmbeddingResultDto>> GenerateEmbeddingAsync(
        string text,
        CancellationToken cancellationToken = default);
}