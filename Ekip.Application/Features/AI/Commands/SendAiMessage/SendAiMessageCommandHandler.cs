using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.AI;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.AI;
using Ekip.Application.Interfaces.Repositories.AI;
using Ekip.Domain.Entities.AI;
using Ekip.Domain.Enums.AI;
using Ekip.Domain.Errors.AI;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.AI.Commands.SendAiMessage;

internal sealed class SendAiMessageCommandHandler(
    IAiConversationRepository conversationRepository,
    IAiQueries aiQueries,
    IAiCompanionService aiCompanionService,
    ICacheService cacheService,
    IUnitOfWork unitOfWork) : ICommandHandler<SendAiMessageCommand, SendAiMessageResultDto>
{
    private const int DefaultDailyQuota = 10;
    private const int HistoryWindowSize = 12;
    private const int DiscoveryCandidateLimit = 8;
    private static readonly TimeSpan IdempotencyTtl = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(45);

    public async Task<Result<SendAiMessageResultDto>> Handle(
        SendAiMessageCommand request,
        CancellationToken cancellationToken)
    {
        var idempotencyCacheKey = RedisSchemaKey.SendAiMessageIdempotency(request.UserId, request.IdempotencyKey);
        var cachedResult = await cacheService.GetAsync<SendAiMessageResultDto>(idempotencyCacheKey, cancellationToken);
        if (cachedResult is not null)
            return cachedResult;

        var existingTurn = await conversationRepository.GetTurnByIdempotencyKeyAsync(
            request.ConversationId,
            request.IdempotencyKey,
            cancellationToken);

        if (existingTurn.Count > 0)
        {
            var assistantMsg = existingTurn.FirstOrDefault(m => !m.SentByUser);
            var userMsg = existingTurn.FirstOrDefault(m => m.SentByUser);

            if (assistantMsg is not null && userMsg is not null)
            {
                var reconstructed = new SendAiMessageResultDto(
                    request.ConversationId,
                    userMsg.Id,
                    assistantMsg.Id,
                    assistantMsg.Content,
                    assistantMsg.TokensUsed,
                    assistantMsg.SuggestedEkipIds.ToList(),
                    0,
                    assistantMsg.CreatedAtUtc);

                await cacheService.SetAsync(idempotencyCacheKey, reconstructed, IdempotencyTtl, cancellationToken);
                return reconstructed;
            }
        }

        var lockKey = RedisSchemaKey.AiConversationLock(request.ConversationId);
        var lockCount = await cacheService.IncrementAsync(lockKey, LockTtl, cancellationToken);
        if (lockCount > 1)
            return AiErrors.ConversationBusy;

        try
        {
            var access = await aiQueries.GetConversationAccessAsync(request.ConversationId, cancellationToken);
            if (access is null)
                return AiErrors.ConversationNotFound;

            if (access.UserId != request.UserId)
                return AiErrors.ConversationAccessDenied;

            var utcNow = DateTime.UtcNow;
            var quotaContext = await aiQueries.GetUserQuotaAndContextAsync(
                request.UserId,
                utcNow,
                DefaultDailyQuota,
                cancellationToken);

            var nextResetUtc = utcNow.Date.AddDays(1);
            var quotaTtl = nextResetUtc - utcNow;
            var quotaKey = RedisSchemaKey.AiDailyQuota(request.UserId, DateOnly.FromDateTime(utcNow));

            var (allowed, currentCount) = await cacheService.TryIncrementWithLimitAsync(
                quotaKey,
                quotaContext.DailyLimit,
                quotaContext.DbUsedToday,
                quotaTtl,
                cancellationToken);

            if (!allowed)
                return AiErrors.DailyQuotaExceeded;

            IReadOnlyList<AiCandidateEkipDto> candidateEkips = [];
            var recentMessages = await conversationRepository.GetRecentMessagesAsync(
                request.ConversationId,
                HistoryWindowSize,
                cancellationToken);

            var conversationSummary = await conversationRepository.GetByIdAsync(request.ConversationId, cancellationToken);
            if (conversationSummary is null)
            {
                await cacheService.DecrementFloorZeroAsync(quotaKey, cancellationToken);
                return AiErrors.ConversationNotFound;
            }

            if (conversationSummary.ContextMode == AIContextMode.EkipDiscovery)
            {
                candidateEkips = await aiQueries.FindDiscoveryCandidateEkipsAsync(
                    quotaContext.CityId,
                    quotaContext.PersonalityVector,
                    utcNow,
                    DiscoveryCandidateLimit,
                    cancellationToken);
            }

            var historyItems = recentMessages
                .Select(m => new AiCompanionHistoryItem(m.SentByUser, m.Content))
                .ToList();

            var companionRequest = new AiCompanionRequest(
                request.UserId,
                conversationSummary.Id,
                conversationSummary.ContextMode,
                request.Content.Trim(),
                quotaContext.PersonaSummary,
                historyItems,
                candidateEkips);

            var replyResult = await aiCompanionService.GenerateReplyAsync(companionRequest, cancellationToken);
            if (replyResult.IsFailure)
            {
                await cacheService.DecrementFloorZeroAsync(quotaKey, cancellationToken);
                return replyResult.Error;
            }

            var reply = replyResult.Value;

            var userMessageResult = AIMessage.CreateUserMessage(
                request.ConversationId,
                request.IdempotencyKey,
                request.Content);

            if (userMessageResult.IsFailure)
            {
                await cacheService.DecrementFloorZeroAsync(quotaKey, cancellationToken);
                return userMessageResult.Error;
            }

            var assistantMessageResult = AIMessage.CreateAssistantMessage(
                request.ConversationId,
                request.IdempotencyKey,
                reply.Content,
                reply.TokensUsed,
                reply.SuggestedEkipIds);

            if (assistantMessageResult.IsFailure)
            {
                await cacheService.DecrementFloorZeroAsync(quotaKey, cancellationToken);
                return assistantMessageResult.Error;
            }

            var userMessage = userMessageResult.Value;
            var assistantMessage = assistantMessageResult.Value;

            var txResult = await unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                var conversation = await conversationRepository.GetForUpdateAsync(request.ConversationId, ct);
                if (conversation is null)
                    return Result.Failure(AiErrors.ConversationNotFound);

                if (conversation.UserId != request.UserId)
                    return Result.Failure(AiErrors.ConversationAccessDenied);

                if (conversation.IsDeleted)
                    return Result.Failure(AiErrors.ConversationDeleted);

                conversationRepository.AddMessage(userMessage);
                conversationRepository.AddMessage(assistantMessage);

                var recordResult = conversation.RecordMessageExchange(
                    userMessage.Id,
                    assistantMessage.Id,
                    reply.TokensUsed,
                    utcNow,
                    reply.SuggestedConversationTitle);

                if (recordResult.IsFailure)
                    return recordResult;

                await unitOfWork.SaveChangesAsync(ct);
                return Result.Success();
            }, cancellationToken);

            if (txResult.IsFailure)
            {
                await cacheService.DecrementFloorZeroAsync(quotaKey, cancellationToken);
                return txResult.Error;
            }

            var remainingQuota = Math.Max(0, quotaContext.DailyLimit - (int)currentCount);
            var responseDto = new SendAiMessageResultDto(
                request.ConversationId,
                userMessage.Id,
                assistantMessage.Id,
                assistantMessage.Content,
                assistantMessage.TokensUsed,
                assistantMessage.SuggestedEkipIds.ToList(),
                remainingQuota,
                assistantMessage.CreatedAtUtc);

            await cacheService.SetAsync(idempotencyCacheKey, responseDto, IdempotencyTtl, cancellationToken);

            return responseDto;
        }
        finally
        {
            await cacheService.RemoveAsync(lockKey, CancellationToken.None);
        }
    }
}