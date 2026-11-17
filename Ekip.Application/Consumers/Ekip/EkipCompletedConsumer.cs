using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.AI;
using Ekip.Application.Interfaces.Repositories.Ekip;
using Ekip.Domain.Entities.Ekip;
using Ekip.Domain.Events.Ekip;
using MassTransit;

namespace Ekip.Application.Consumers.Ekip;

public sealed class EkipCompletedConsumer(
    IEkipRepository ekipRepository,
    IEkipMemberRepository ekipMemberRepository,
    IRecurringEkipRepository recurringEkipRepository,
    IEkipSemanticVectorRepository vectorRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IConsumer<EkipCompletedDomainEvent>
{
    public async Task Consume(ConsumeContext<EkipCompletedDomainEvent> context)
    {
        var message = context.Message;
        var ct = context.CancellationToken;
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var vector = await vectorRepository.GetByEkipIdAsync(message.EkipId, ct);
        vector?.UpdateAvailability(false, utcNow);

        if (message.RecurringEkipId is { } recurringId)
        {
            var nextIdempotencyKey = context.MessageId ?? Guid.CreateVersion7();

            if (!await ekipRepository.ExistsByIdempotencyKeyAsync(nextIdempotencyKey, ct))
            {
                var recurring = await recurringEkipRepository.GetForUpdateAsync(recurringId, ct);
                if (recurring is { IsActive: true })
                {
                    var spawnResult = recurring.SpawnNextOccurrence(utcNow);
                    if (spawnResult.IsSuccess)
                    {
                        var sourceEkip = await ekipRepository.GetByIdAsync(recurring.SourceEkipId, ct);
                        if (sourceEkip is not null)
                        {
                            var nextEventDateTime = spawnResult.Value;
                            var nextJoinDeadline = nextEventDateTime.AddHours(-recurring.JoinDeadlineOffsetHours);
                            if (nextJoinDeadline <= utcNow)
                                nextJoinDeadline = nextEventDateTime.AddMinutes(-30);

                            var companionIds = sourceEkip.HostCompanions
                                .Select(c => c.CompanionUserId)
                                .ToList();

                            var nextEkipResult = Domain.Entities.Ekip.Ekip.Create(
                                idempotencyKey: nextIdempotencyKey,
                                creatorId: sourceEkip.CreatorId,
                                title: sourceEkip.Title,
                                description: sourceEkip.Description,
                                category: sourceEkip.Category,
                                subCategory: sourceEkip.SubCategory,
                                cityId: sourceEkip.CityId,
                                exactLocationPoint: sourceEkip.ExactLocationPoint,
                                locationName: sourceEkip.LocationName,
                                addressDetail: sourceEkip.AddressDetail,
                                isDetailsPrivate: sourceEkip.IsDetailsPrivate,
                                hostComposition: sourceEkip.HostComposition,
                                minMembers: sourceEkip.MinMembers,
                                maxMembers: sourceEkip.MaxMembers,
                                eventDateTimeUtc: nextEventDateTime,
                                joinDeadlineUtc: nextJoinDeadline,
                                durationHours: sourceEkip.DurationHours,
                                joinCriteria: sourceEkip.JoinCriteria,
                                utcNow: utcNow,
                                estimatedCost: sourceEkip.EstimatedCost,
                                recurringEkipId: recurring.Id,
                                sponsoredPlaceId: sourceEkip.SponsoredPlaceId,
                                hostCompanionUserIds: companionIds,
                                tags: sourceEkip.Tags,
                                mediaAssetIds: sourceEkip.MediaAssetIds);

                            if (nextEkipResult.IsFailure)
                                throw new InvalidOperationException(nextEkipResult.Error.Message);

                            var hostMemberResult = EkipMember.CreateHost(
                                nextEkipResult.Value.Id,
                                sourceEkip.CreatorId,
                                utcNow);

                            if (hostMemberResult.IsFailure)
                                throw new InvalidOperationException(hostMemberResult.Error.Message);

                            ekipRepository.Add(nextEkipResult.Value);
                            ekipMemberRepository.Add(hostMemberResult.Value);
                        }
                    }
                }
            }
        }

        await unitOfWork.SaveChangesAsync(ct);
    }
}