using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Gamification;
using Ekip.Domain.Entities.Gamification;
using Ekip.Domain.Entities.Review;
using Ekip.Domain.Enums.Gamification;
using Ekip.Domain.Enums.Review;
using Ekip.Domain.Events.Review;
using Ekip.Domain.Policies;
using MassTransit;

namespace Ekip.Application.Consumers.Gamification;

public sealed class ProfileReviewModerationCompletedConsumer(
    IGamificationRepository gamificationRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IConsumer<ProfileReviewModerationCompletedDomainEvent>
{
    public async Task Consume(ConsumeContext<ProfileReviewModerationCompletedDomainEvent> context)
    {
        var message = context.Message;
        var ct = context.CancellationToken;

        var wasApproved = message.OldStatus == ProfileReviewModerationStatus.Approved;
        var isNowApproved = message.NewStatus == ProfileReviewModerationStatus.Approved;

        if (wasApproved == isNowApproved)
            return;

        var idempotencyKey = context.MessageId ?? message.ReviewId;
        if (await gamificationRepository.LedgerEntryExistsAsync(idempotencyKey, ct))
            return;

        var summary = await gamificationRepository.GetSummaryForUpdateAsync(message.TargetUserId, ct)
            ?? throw new InvalidOperationException($"Gamification summary was not found for user '{message.TargetUserId}'.");

        var rewardResult = ReputationPolicy.GetRatingReward(message.Score);
        if (rewardResult.IsFailure)
            throw new InvalidOperationException(rewardResult.Error.Message);

        var delta = rewardResult.Value;
        var isApproval = !wasApproved && isNowApproved;
        int xpNet;
        int honorNet;
        string description;

        if (isApproval)
        {
            var recordResult = summary.RecordRating(message.Score);
            if (recordResult.IsFailure)
                throw new InvalidOperationException(recordResult.Error.Message);

            xpNet = delta.XpDelta;
            honorNet = delta.HonorDelta;
            description = $"Moderated profile rating ({message.Score} stars) approved.";
        }
        else
        {
            var revertResult = summary.RevertRating(message.Score);
            if (revertResult.IsFailure)
                throw new InvalidOperationException(revertResult.Error.Message);

            xpNet = -delta.XpDelta;
            honorNet = -delta.HonorDelta;
            description = $"Moderated profile rating ({message.Score} stars) reverted after rejection.";
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        if (xpNet != 0 || honorNet != 0)
        {
            var reputationResult = isApproval
                ? summary.ApplyReputationEvent(ReputationEventType.UserRated, delta.XpDelta, delta.HonorDelta, utcNow)
                : summary.RevertReputationEvent(ReputationEventType.UserRated, delta.XpDelta, delta.HonorDelta, utcNow);

            if (reputationResult.IsFailure)
                throw new InvalidOperationException(reputationResult.Error.Message);

            var ledgerResult = ReputationLedger.Create(
                userId: message.TargetUserId,
                eventType: ReputationEventType.UserRated,
                xpDelta: xpNet,
                xpBalanceAfter: summary.TotalXp,
                honorDelta: honorNet,
                honorBalanceAfter: summary.TotalHonor,
                idempotencyKey: idempotencyKey,
                actorId: null,
                description: description,
                referenceEntityType: nameof(ProfileReview),
                referenceEntityId: message.ReviewId);

            if (ledgerResult.IsFailure)
                throw new InvalidOperationException(ledgerResult.Error.Message);

            gamificationRepository.AddLedgerEntry(ledgerResult.Value);
        }

        await unitOfWork.SaveChangesAsync(ct);
    }
}