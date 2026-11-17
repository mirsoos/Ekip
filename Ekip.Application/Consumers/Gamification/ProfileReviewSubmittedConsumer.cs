using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Gamification;
using Ekip.Domain.Entities.Gamification;
using Ekip.Domain.Entities.Review;
using Ekip.Domain.Enums.Gamification;
using Ekip.Domain.Events.Review;
using Ekip.Domain.Policies;
using MassTransit;

namespace Ekip.Application.Consumers.Gamification;

public sealed class ProfileReviewSubmittedConsumer(
    IGamificationRepository gamificationRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IConsumer<ProfileReviewSubmittedDomainEvent>
{
    public async Task Consume(ConsumeContext<ProfileReviewSubmittedDomainEvent> context)
    {
        var message = context.Message;
        var ct = context.CancellationToken;

        if (message.RequiresAiScan)
            return;

        var idempotencyKey = context.MessageId ?? message.ReviewId;
        if (await gamificationRepository.LedgerEntryExistsAsync(idempotencyKey, ct))
            return;

        var summary = await gamificationRepository.GetSummaryForUpdateAsync(message.TargetUserId, ct)
            ?? throw new InvalidOperationException($"Gamification summary was not found for user '{message.TargetUserId}'.");

        var recordResult = summary.RecordRating(message.Score);
        if (recordResult.IsFailure)
            throw new InvalidOperationException(recordResult.Error.Message);

        var rewardResult = ReputationPolicy.GetRatingReward(message.Score);
        if (rewardResult.IsFailure)
            throw new InvalidOperationException(rewardResult.Error.Message);

        var delta = rewardResult.Value;
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        if (delta.XpDelta != 0 || delta.HonorDelta != 0)
        {
            var applyResult = summary.ApplyReputationEvent(
                ReputationEventType.UserRated,
                delta.XpDelta,
                delta.HonorDelta,
                utcNow);

            if (applyResult.IsFailure)
                throw new InvalidOperationException(applyResult.Error.Message);

            var ledgerResult = ReputationLedger.Create(
                userId: message.TargetUserId,
                eventType: ReputationEventType.UserRated,
                xpDelta: delta.XpDelta,
                xpBalanceAfter: summary.TotalXp,
                honorDelta: delta.HonorDelta,
                honorBalanceAfter: summary.TotalHonor,
                idempotencyKey: idempotencyKey,
                actorId: message.AuthorUserId,
                description: $"Profile rating ({message.Score} stars) received.",
                referenceEntityType: nameof(ProfileReview),
                referenceEntityId: message.ReviewId);

            if (ledgerResult.IsFailure)
                throw new InvalidOperationException(ledgerResult.Error.Message);

            gamificationRepository.AddLedgerEntry(ledgerResult.Value);
        }

        await unitOfWork.SaveChangesAsync(ct);
    }
}