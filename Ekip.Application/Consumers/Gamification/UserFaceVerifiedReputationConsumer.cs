using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Gamification;
using Ekip.Domain.Entities.Gamification;
using Ekip.Domain.Entities.User;
using Ekip.Domain.Enums.Gamification;
using Ekip.Domain.Events.User;
using Ekip.Domain.Policies;
using MassTransit;

namespace Ekip.Application.Consumers.Gamification;

public sealed class UserFaceVerifiedReputationConsumer(
    IGamificationRepository gamificationRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IConsumer<UserFaceVerifiedDomainEvent>
{
    public async Task Consume(ConsumeContext<UserFaceVerifiedDomainEvent> context)
    {
        var message = context.Message;
        var ct = context.CancellationToken;

        var idempotencyKey = context.MessageId ?? message.EventId;
        if (await gamificationRepository.LedgerEntryExistsAsync(idempotencyKey, ct))
            return;

        var summary = await gamificationRepository.GetSummaryForUpdateAsync(message.UserId, ct);
        if (summary is null)
            return;

        if (summary.AggregatedCounters.Any(c => c.EventType == ReputationEventType.FaceVerified))
            return;

        var rewardResult = ReputationPolicy.GetReward(ReputationEventType.FaceVerified);
        if (rewardResult.IsFailure)
            throw new InvalidOperationException(rewardResult.Error.Message);

        var delta = rewardResult.Value;
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var applyResult = summary.ApplyReputationEvent(
            ReputationEventType.FaceVerified,
            delta.XpDelta,
            delta.HonorDelta,
            utcNow);

        if (applyResult.IsFailure)
            throw new InvalidOperationException(applyResult.Error.Message);

        var ledgerResult = ReputationLedger.Create(
            userId: message.UserId,
            eventType: ReputationEventType.FaceVerified,
            xpDelta: delta.XpDelta,
            xpBalanceAfter: summary.TotalXp,
            honorDelta: delta.HonorDelta,
            honorBalanceAfter: summary.TotalHonor,
            idempotencyKey: idempotencyKey,
            actorId: message.UserId,
            description: "Face verification completed.",
            referenceEntityType: nameof(UserAccount),
            referenceEntityId: message.UserId);

        if (ledgerResult.IsFailure)
            throw new InvalidOperationException(ledgerResult.Error.Message);

        gamificationRepository.AddLedgerEntry(ledgerResult.Value);
        await unitOfWork.SaveChangesAsync(ct);
    }
}