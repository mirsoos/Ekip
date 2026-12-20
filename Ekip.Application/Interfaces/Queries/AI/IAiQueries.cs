using Ekip.Application.Contracts;
using Ekip.Application.DTOs.AI;

namespace Ekip.Application.Interfaces.Queries.AI;

public interface IAiQueries
{
    Task<CursorPagedResult<AiConversationSummaryDto>> GetUserConversationsAsync(
        Guid userId,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<AiConversationAccessDto?> GetConversationAccessAsync(
        Guid conversationId,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResult<AiMessageDto>> GetConversationMessagesAsync(
        Guid conversationId,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<AiUserQuotaContextDto> GetUserQuotaAndContextAsync(
        Guid userId,
        DateTime utcNow,
        int defaultFreeDailyQuota,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AiCandidateEkipDto>> FindDiscoveryCandidateEkipsAsync(
        Guid? cityId,
        float[]? userVector,
        DateTime utcNow,
        int limit,
        CancellationToken cancellationToken = default);

    Task<AiUserMemorySnapshotDto?> GetMemoryExtractionUserSnapshotAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<AiEkipEmbeddingSourceDto?> GetEkipEmbeddingSourceAsync(
        Guid ekipId,
        CancellationToken cancellationToken = default);
}