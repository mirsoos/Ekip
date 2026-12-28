using Ekip.Application.Helpers;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.AI;
using Ekip.Application.Interfaces.Repositories.AI;
using Ekip.Domain.Entities.AI;
using Ekip.Domain.Events.User;
using MassTransit;
using Ekip.Domain.Errors.AI;

namespace Ekip.Application.Consumers.AI;

public sealed class UserProfileUpdatedSemanticVectorConsumer(
    IUserIdentityVectorRepository userIdentityVectorRepository,
    IAiQueries aiQueries,
    IEmbeddingService embeddingService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IConsumer<UserProfileUpdatedDomainEvent>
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
        var document = EmbeddingTextBuilder.BuildUserIdentityDocument(
            snapshot.Bio, snapshot.Interests, existing?.AiPersonaSummary);

        // Fetch and validate the replacement before changing tracked metadata.
        if (!string.IsNullOrWhiteSpace(document))
        {
            var embedding = await embeddingService.GenerateEmbeddingAsync(document, ct);
            if (embedding.IsFailure)
            {
                if (embedding.Error == AiErrors.ProviderUnavailable)
                    throw new EmbeddingUnavailableException(message.UserId);
                throw new InvalidOperationException(embedding.Error.Code);
            }

            if (existing is null)
            {
                var created = UserIdentityVector.Create(
                    message.UserId, embedding.Value.Vector, snapshot.UserGender,
                    snapshot.BirthYear, utcNow, snapshot.CityId,
                    currentLevel: snapshot.CurrentLevel, totalHonor: snapshot.TotalHonor);
                if (created.IsFailure)
                    throw new InvalidOperationException(created.Error.Code);

                userIdentityVectorRepository.Add(created.Value);
            }
            else
            {
                var updated = existing.UpdateVector(embedding.Value.Vector, existing.AiPersonaSummary);
                if (updated.IsFailure)
                    throw new InvalidOperationException(updated.Error.Code);
            }
        }
        else if (existing is null)
            return;

        if (existing is not null)
        {
            var sync = existing.SyncProfileMetadata(snapshot.CityId, snapshot.UserGender, snapshot.BirthYear, utcNow);
            if (sync.IsFailure)
                throw new InvalidOperationException(sync.Error.Code);
        }

        await unitOfWork.SaveChangesAsync(ct);
    }
}

public sealed class EmbeddingUnavailableException(Guid userId)
    : Exception($"Identity embedding provider unavailable for user {userId}.");