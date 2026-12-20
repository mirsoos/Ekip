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
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<SendAiMessageCommand, SendAiMessageResultDto>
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

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;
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

            var quotaConsumed = true;
            try
            {
                IReadOnlyList<AiCandidateEkipDto> candidateEkips = [];
                if (access.ContextMode == AIContextMode.EkipDiscovery)
                {
                    candidateEkips = await aiQueries.FindDiscoveryCandidateEkipsAsync(
                        quotaContext.CityId,
                        quotaContext.PersonalityVector,
                        utcNow,
                        DiscoveryCandidateLimit,
                        cancellationToken);
                }

                var recentMessages = await conversationRepository.GetRecentMessagesAsync(
                    access.Id,
                    HistoryWindowSize,
                    cancellationToken);

                var historyItems = recentMessages
                    .Select(m => new AiCompanionHistoryItem(m.SentByUser, m.Content))
                    .ToList();

                var companionRequest = new AiCompanionRequest(
                    request.UserId,
                    access.Id,
                    access.ContextMode,
                    request.Content.Trim(),
                    quotaContext.PersonaSummary,
                    historyItems,
                    candidateEkips,
                    quotaContext.FirstName,
                    quotaContext.Bio,
                    quotaContext.JobTitle,
                    quotaContext.MbtiTypes,
                    quotaContext.Interests,
                    quotaContext.TimeZoneId);

                var replyResult = await aiCompanionService.GenerateReplyAsync(companionRequest, cancellationToken);
                if (replyResult.IsFailure)
                    return replyResult.Error;

                var reply = replyResult.Value;

                var validatedSuggestedIds = FilterSuggestedIds(
                    access.ContextMode,
                    candidateEkips,
                    reply.SuggestedEkipIds);

                var userMessageResult = AIMessage.CreateUserMessage(
                    request.ConversationId,
                    request.IdempotencyKey,
                    request.Content);

                if (userMessageResult.IsFailure)
                    return userMessageResult.Error;

                var assistantMessageResult = AIMessage.CreateAssistantMessage(
                    request.ConversationId,
                    request.IdempotencyKey,
                    reply.Content,
                    reply.TokensUsed,
                    validatedSuggestedIds);

                if (assistantMessageResult.IsFailure)
                    return assistantMessageResult.Error;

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
                    return txResult.Error;

                quotaConsumed = false;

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
                if (quotaConsumed)
                    await cacheService.DecrementFloorZeroAsync(quotaKey, CancellationToken.None);
            }
        }
        finally
        {
            await cacheService.RemoveAsync(lockKey, CancellationToken.None);
        }
    }

    private static IReadOnlyList<Guid> FilterSuggestedIds(
        AIContextMode contextMode,
        IReadOnlyList<AiCandidateEkipDto> candidateEkips,
        IReadOnlyList<Guid> rawSuggestedIds)
    {
        if (contextMode != AIContextMode.EkipDiscovery || candidateEkips.Count == 0 || rawSuggestedIds.Count == 0)
            return [];

        var allowed = new HashSet<Guid>(candidateEkips.Select(c => c.EkipId));
        var seen = new HashSet<Guid>();
        var filtered = new List<Guid>();

        foreach (var id in rawSuggestedIds)
        {
            if (allowed.Contains(id) && seen.Add(id))
            {
                filtered.Add(id);
                if (filtered.Count >= AIMessage.MaxSuggestedEkips)
                    break;
            }
        }

        return filtered;
    }
}