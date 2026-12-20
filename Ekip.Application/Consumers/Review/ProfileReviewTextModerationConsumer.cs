using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Review;
using Ekip.Domain.Enums.Review;
using Ekip.Domain.Events.Review;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Ekip.Application.Consumers.Review;

public sealed class ProfileReviewTextModerationConsumer(
    IProfileReviewRepository profileReviewRepository,
    ITextModerationService textModerationService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<ProfileReviewTextModerationConsumer> logger) : IConsumer<ProfileReviewSubmittedDomainEvent>
{
    public async Task Consume(ConsumeContext<ProfileReviewSubmittedDomainEvent> context)
    {
        var message = context.Message;
        var ct = context.CancellationToken;

        if (!message.RequiresAiScan)
            return;

        var review = await profileReviewRepository.GetByIdAsync(message.ReviewId, ct);
        if (review is null ||
            review.ModerationStatus != ProfileReviewModerationStatus.PendingByAI ||
            string.IsNullOrWhiteSpace(review.CommentText))
        {
            return;
        }

        var scan = await textModerationService.ScanTextAsync(review.CommentText, ct);
        if (!scan.IsSuccess || !scan.ToxicityScore.HasValue)
        {
            logger.LogWarning(
                "Text moderation failed for ProfileReview '{ReviewId}'; leaving status PendingByAI. Error: {Error}",
                message.ReviewId,
                scan.ErrorMessage);

            return;
        }

        var thresholds = textModerationService.Thresholds;
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var applyResult = review.ApplyAiModerationResult(
            scan.ToxicityScore.Value,
            thresholds.ApproveThreshold,
            thresholds.RejectThreshold,
            utcNow);

        if (applyResult.IsFailure)
        {
            logger.LogWarning(
                "Could not apply moderation result to ProfileReview '{ReviewId}' ({ErrorCode}).",
                message.ReviewId,
                applyResult.Error.Code);

            return;
        }

        await unitOfWork.SaveChangesAsync(ct);
    }
}