using Ekip.Application.DTOs.AI;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.AI;
using Ekip.Application.Interfaces.Repositories.AI;
using Ekip.Domain.Entities.AI;
using Ekip.Domain.Events.AI;
using MassTransit;

namespace Ekip.Application.Consumers.AI;

public sealed class AiMemoryExtractionConsumer(
    IAiConversationRepository conversationRepository,
    IUserIdentityVectorRepository userIdentityVectorRepository,
    IAiQueries aiQueries,
    IAiMemoryExtractionService memoryExtractionService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IConsumer<AiMessageExchangedDomainEvent>
{
    private const int MinMessageThreshold = 4;
    private const int MaxMessagesTake = 30;

    public async Task Consume(ConsumeContext<AiMessageExchangedDomainEvent> context)
    {
        var message = context.Message;
        var ct = context.CancellationToken;

        var conversation = await conversationRepository.GetForUpdateAsync(message.ConversationId, ct);
        if (conversation is null || conversation.IsDeleted)
            return;

        var unextractedMessages = await conversationRepository.GetUnextractedMessagesAsync(
            conversation.Id,
            conversation.LastMemoryExtractedAtUtc,
            MaxMessagesTake,
            ct);

        if (unextractedMessages.Count < MinMessageThreshold)
            return;

        var userSnapshot = await aiQueries.GetMemoryExtractionUserSnapshotAsync(message.UserId, ct);
        if (userSnapshot is null)
            return;

        var existingIdentityVector = await userIdentityVectorRepository.GetForUpdateAsync(message.UserId, ct);

        var historyItems = unextractedMessages
            .Select(m => new AiCompanionHistoryItem(m.SentByUser, m.Content))
            .ToList();

        var extractionRequest = new AiMemoryExtractionRequest(
            message.UserId,
            existingIdentityVector?.AiPersonaSummary,
            userSnapshot.Bio,
            userSnapshot.Interests,
            historyItems);

        var extractionResult = await memoryExtractionService.ExtractPersonaAsync(extractionRequest, ct);
        if (extractionResult.IsFailure)
            return;

        var extracted = extractionResult.Value;
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        if (existingIdentityVector is not null)
        {
            var updateResult = existingIdentityVector.UpdateVector(
                extracted.PersonalityVector,
                extracted.PersonaSummary);

            if (updateResult.IsFailure)
                return;
        }
        else
        {
            var createResult = UserIdentityVector.Create(
                userId: message.UserId,
                personalityVector: extracted.PersonalityVector,
                gender: userSnapshot.UserGender,
                birthYear: userSnapshot.BirthYear,
                utcNow: utcNow,
                cityId: userSnapshot.CityId,
                aiPersonaSummary: extracted.PersonaSummary,
                currentLevel: userSnapshot.CurrentLevel,
                totalHonor: userSnapshot.TotalHonor);

            if (createResult.IsFailure)
                return;

            userIdentityVectorRepository.Add(createResult.Value);
        }

        var lastMessageCreatedAtUtc = unextractedMessages[^1].CreatedAtUtc;
        var markResult = conversation.MarkMemoryExtracted(lastMessageCreatedAtUtc);
        if (markResult.IsFailure)
            return;

        await unitOfWork.SaveChangesAsync(ct);
    }
}