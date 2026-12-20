using System.Text;
using Ekip.Application.DTOs.AI;
using Ekip.Application.Interfaces;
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

        var vector = DeterministicEmbeddingService.GenerateUnitVector(summary);

        return Task.FromResult(Result<AiMemoryExtractionResult>.Success(
            new AiMemoryExtractionResult(summary, vector)));
    }
}