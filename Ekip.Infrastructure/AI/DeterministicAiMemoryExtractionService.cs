using System.Security.Cryptography;
using System.Text;
using Ekip.Application.DTOs.AI;
using Ekip.Application.Interfaces;
using Ekip.Domain.Entities.AI;
using Ekip.Domain.Results;

namespace Ekip.Infrastructure.AI;

internal sealed class DeterministicAiMemoryExtractionService : IAiMemoryExtractionService
{
    public Task<Result<AiMemoryExtractionResult>> ExtractPersonaAsync(
        AiMemoryExtractionRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var sb = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(request.ExistingPersonaSummary))
        {
            sb.Append(request.ExistingPersonaSummary.Trim());
            sb.Append(" | ");
        }

        if (request.Interests.Count > 0)
        {
            sb.Append("Interests: ");
            sb.Append(string.Join(", ", request.Interests.Take(10)));
            sb.Append(". ");
        }

        var userPrompts = request.NewMessages
            .Where(m => m.SentByUser)
            .Select(m => m.Content.Trim())
            .TakeLast(5);

        sb.Append("Recent topics: ");
        sb.Append(string.Join("; ", userPrompts));

        var summary = sb.ToString().Trim();
        if (summary.Length > 4000)
            summary = summary[^4000..];

        var vector = GenerateDeterministicUnitVector(summary);

        return Task.FromResult(Result<AiMemoryExtractionResult>.Success(
            new AiMemoryExtractionResult(summary, vector)));
    }

    private static float[] GenerateDeterministicUnitVector(string seedText)
    {
        var vector = new float[UserIdentityVector.VectorDimensions];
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