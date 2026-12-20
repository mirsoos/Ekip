using Ekip.Application.Helpers;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.AI;
using Ekip.Application.Interfaces.Repositories.AI;
using Ekip.Domain.Entities.AI;
using Ekip.Domain.Events.User;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Ekip.Application.Consumers.AI;

public sealed class UserProfileUpdatedSemanticVectorConsumer(
    IUserIdentityVectorRepository userIdentityVectorRepository,
    IAiQueries aiQueries,
    IEmbeddingService embeddingService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<UserProfileUpdatedSemanticVectorConsumer> logger) : IConsumer<UserProfileUpdatedDomainEvent>
{
    public async Task Consume(ConsumeContext<UserProfileUpdatedDomainEvent> context)
    {
        var message = context.Message;
        var ct = context.CancellationToken;

        var snapshot = await aiQueries.GetMemoryExtractionUserSnapshotAsync(message.UserId, ct);
        if (snapshot is null)
            return;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var existing = await userIdentityVectorRepository.GetForUpdateAsync(message.UserId, ct);
        var hasChanges = false;

        if (existing is not null)
        {
            var syncResult = existing.SyncProfileMetadata(
                snapshot.CityId,
                snapshot.UserGender,
                snapshot.BirthYear,
                utcNow);

            if (syncResult.IsSuccess)
                hasChanges = true;
            else
                logger.LogWarning(
                    "Failed to sync profile metadata on UserIdentityVector for user '{UserId}' ({ErrorCode}).",
                    message.UserId,
                    syncResult.Error.Code);
        }

        var document = EmbeddingTextBuilder.BuildUserIdentityDocument(
            snapshot.Bio,
            snapshot.Interests,
            existing?.AiPersonaSummary);

        if (!string.IsNullOrWhiteSpace(document))
        {
            var embeddingResult = await embeddingService.GenerateEmbeddingAsync(document, ct);
            if (embeddingResult.IsSuccess)
            {
                if (existing is not null)
                {
                    var updateResult = existing.UpdateVector(
                        embeddingResult.Value.Vector,
                        existing.AiPersonaSummary);

                    if (updateResult.IsSuccess)
                        hasChanges = true;
                }
                else
                {
                    var createResult = UserIdentityVector.Create(
                        userId: message.UserId,
                        personalityVector: embeddingResult.Value.Vector,
                        gender: snapshot.UserGender,
                        birthYear: snapshot.BirthYear,
                        utcNow: utcNow,
                        cityId: snapshot.CityId,
                        aiPersonaSummary: null,
                        currentLevel: snapshot.CurrentLevel,
                        totalHonor: snapshot.TotalHonor);

                    if (createResult.IsSuccess)
                    {
                        userIdentityVectorRepository.Add(createResult.Value);
                        hasChanges = true;
                    }
                }
            }
            else
            {
                logger.LogWarning(
                    "Failed to refresh identity embedding for user '{UserId}' ({ErrorCode}).",
                    message.UserId,
                    embeddingResult.Error.Code);
            }
        }

        if (hasChanges)
            await unitOfWork.SaveChangesAsync(ct);
    }
}