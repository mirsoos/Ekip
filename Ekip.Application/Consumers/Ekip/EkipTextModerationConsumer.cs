using System.Text;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Ekip;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Events.Ekip;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Ekip.Application.Consumers.Ekip;

public sealed class EkipTextModerationConsumer(
    IEkipRepository ekipRepository,
    ITextModerationService textModerationService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<EkipTextModerationConsumer> logger) : IConsumer<EkipCreatedDomainEvent>
{
    public async Task Consume(ConsumeContext<EkipCreatedDomainEvent> context)
    {
        var message = context.Message;
        var ct = context.CancellationToken;

        var ekip = await ekipRepository.GetForUpdateAsync(message.EkipId, ct);
        if (ekip is null || ekip.ModerationStatus != EkipModerationStatus.PendingByAI)
            return;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var combinedText = BuildModerationText(ekip);

        var scan = await textModerationService.ScanTextAsync(combinedText, ct);
        if (!scan.IsSuccess || !scan.ToxicityScore.HasValue)
        {
            logger.LogWarning(
                "Text moderation failed for Ekip '{EkipId}'; escalating to admin queue. Error: {Error}",
                message.EkipId,
                scan.ErrorMessage);

            ekip.EscalateModerationToAdmin(utcNow);
            await unitOfWork.SaveChangesAsync(ct);
            return;
        }

        var score = scan.ToxicityScore.Value;
        var thresholds = textModerationService.Thresholds;

        if (score < thresholds.ApproveThreshold)
        {
            var approveResult = ekip.ApproveModeration(utcNow);
            if (approveResult.IsFailure)
                return;
        }
        else if (score >= thresholds.RejectThreshold)
        {
            var reason = string.IsNullOrWhiteSpace(scan.Reason)
                ? "Automated moderation rejected inappropriate content."
                : $"Automated moderation rejected content ({scan.Reason}).";

            var rejectResult = ekip.RejectModeration(reason, utcNow);
            if (rejectResult.IsFailure)
                return;
        }
        else
        {
            ekip.EscalateModerationToAdmin(utcNow);
        }

        await unitOfWork.SaveChangesAsync(ct);
    }

    private static string BuildModerationText(Domain.Entities.Ekip.Ekip ekip)
    {
        var sb = new StringBuilder();
        sb.AppendLine(ekip.Title);
        sb.AppendLine(ekip.SubCategory);
        sb.AppendLine(ekip.LocationName);

        if (ekip.Tags.Count > 0)
            sb.AppendLine(string.Join(", ", ekip.Tags));

        sb.Append(ekip.Description);
        return sb.ToString();
    }
}