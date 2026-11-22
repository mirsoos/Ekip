using System.Text;
using Ekip.Application.DTOs.AI;
using Ekip.Application.Interfaces;
using Ekip.Domain.Entities.AI;
using Ekip.Domain.Enums.AI;
using Ekip.Domain.Results;

namespace Ekip.Infrastructure.AI;

internal sealed class DeterministicAiCompanionService : IAiCompanionService
{
    public Task<Result<AiCompanionReply>> GenerateReplyAsync(
        AiCompanionRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var suggestedIds = new List<Guid>();
        var sb = new StringBuilder();

        switch (request.ContextMode)
        {
            case AIContextMode.EkipDiscovery:
                if (request.CandidateEkips.Count > 0)
                {
                    sb.Append("Based on your request, here are matching upcoming Ekips: ");
                    var top = request.CandidateEkips.Take(3).ToList();
                    for (var i = 0; i < top.Count; i++)
                    {
                        if (i > 0) sb.Append(", ");
                        sb.Append(top[i].Title);
                        suggestedIds.Add(top[i].EkipId);
                    }
                    sb.Append('.');
                }
                else
                {
                    sb.Append("No matching upcoming Ekips were found in your area right now. Try broadening your topic or creating one.");
                }
                break;

            case AIContextMode.EkipCreationAssist:
                sb.Append("Draft Ekip suggestion — Title: \"");
                sb.Append(BuildShortTitle(request.Prompt, 60));
                sb.Append("\", Category: Entertainment, MinMembers: 3. Refine time, location, and join criteria before publishing.");
                break;

            default:
                sb.Append("I received your message and noted your preferences");
                if (!string.IsNullOrWhiteSpace(request.PersonaSummary))
                    sb.Append(" alongside your profile context");
                sb.Append(": ");
                sb.Append(BuildShortTitle(request.Prompt, 200));
                break;
        }

        var content = sb.ToString();
        if (content.Length > AIMessage.MaxContentLength)
            content = content[..AIMessage.MaxContentLength];

        var estimatedTokens = Math.Max(1, (request.Prompt.Length + content.Length) / 4);
        var autoTitle = BuildShortTitle(request.Prompt, 80);

        return Task.FromResult(Result<AiCompanionReply>.Success(
            new AiCompanionReply(content, estimatedTokens, suggestedIds, autoTitle)));
    }

    private static string BuildShortTitle(string prompt, int maxLength)
    {
        var clean = prompt.Trim().ReplaceLineEndings(" ");
        return clean.Length <= maxLength ? clean : clean[..maxLength].TrimEnd();
    }
}