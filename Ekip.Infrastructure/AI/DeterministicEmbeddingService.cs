using System.Security.Cryptography;
using System.Text;
using Ekip.Application.DTOs.AI;
using Ekip.Application.Interfaces;
using Ekip.Domain.Entities.AI;
using Ekip.Domain.Errors.AI;
using Ekip.Domain.Results;

namespace Ekip.Infrastructure.AI;

internal sealed class DeterministicEmbeddingService : IEmbeddingService
{
    public string ActiveModel => "deterministic-sha256-1536";

    public Task<Result<EmbeddingResultDto>> GenerateEmbeddingAsync(
        string text,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(text))
            return Task.FromResult(Result<EmbeddingResultDto>.Failure(AiErrors.InvalidMessageContent));

        var trimmed = text.Trim();
        var vector = GenerateUnitVector(trimmed);
        var estimatedTokens = Math.Max(1, trimmed.Length / 4);

        return Task.FromResult(Result<EmbeddingResultDto>.Success(
            new EmbeddingResultDto(vector, ActiveModel, estimatedTokens)));
    }

    internal static float[] GenerateUnitVector(string seedText)
    {
        var vector = new float[EkipSemanticVector.VectorDimensions];
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(seedText));

        double sumSquares = 0;
        for (var i = 0; i < vector.Length; i++)
        {
            var b = hash[i % hash.Length];
            var v = ((b ^ (i * 31 & 0xFF)) - 128) / 128.0f;
            vector[i] = v;
            sumSquares += v * v;
        }

        var norm = (float)Math.Sqrt(sumSquares);
        if (norm > 0f)
        {
            for (var i = 0; i < vector.Length; i++)
                vector[i] /= norm;
        }

        return vector;
    }
}