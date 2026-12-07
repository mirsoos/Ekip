using Ekip.Domain.Entities.Gamification;
using Ekip.Domain.Enums.Gamification;

namespace Ekip.Application.Interfaces.Repositories.Gamification;

public interface IGamificationRepository
{
    Task<bool> SummaryExistsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<UserGamificationSummary?> GetSummaryForUpdateAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<bool> LedgerEntryExistsAsync(Guid idempotencyKey, CancellationToken cancellationToken = default);
    Task<UserGamificationSummary?> GetSummaryByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    void AddSummary(UserGamificationSummary summary);
    void AddLedgerEntry(ReputationLedger ledgerEntry);

    Task<IReadOnlyList<Badge>> GetActiveAutomaticBadgesAsync(CancellationToken cancellationToken = default);
    Task<HashSet<Guid>> GetUnlockedBadgeIdsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<bool> UserHasBadgeAsync(Guid userId, Guid badgeId, CancellationToken cancellationToken = default);
    void AddUserBadge(UserBadge userBadge);

    Task<IReadOnlyList<Mission>> GetActiveMissionsByEventAsync(
        ReputationEventType eventType,
        CancellationToken cancellationToken = default);
    Task<Mission?> GetMissionByIdAsync(Guid missionId, CancellationToken cancellationToken = default);
    Task<UserMissionProgress?> GetMissionProgressForUpdateAsync(
        Guid userId,
        Guid missionId,
        string periodKey,
        CancellationToken cancellationToken = default);
    void AddMissionProgress(UserMissionProgress progress);
}
