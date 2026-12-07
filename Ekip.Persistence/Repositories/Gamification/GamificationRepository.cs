using Ekip.Application.Interfaces.Repositories.Gamification;
using Ekip.Domain.Entities.Gamification;
using Ekip.Domain.Enums.Gamification;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Persistence.Repositories.Gamification;

internal sealed class GamificationRepository(EkipDbContext dbContext) : IGamificationRepository
{
    public Task<bool> SummaryExistsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Set<UserGamificationSummary>()
            .AnyAsync(s => s.UserId == userId, cancellationToken);
    }

    public async Task<UserGamificationSummary?> GetSummaryForUpdateAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM user_gamification_summary WHERE user_id = {userId} FOR UPDATE",
            cancellationToken);

        return await dbContext.Set<UserGamificationSummary>()
            .FirstOrDefaultAsync(s => s.UserId == userId, cancellationToken);
    }

    public Task<bool> LedgerEntryExistsAsync(
        Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Set<ReputationLedger>()
            .AnyAsync(l => l.IdempotencyKey == idempotencyKey, cancellationToken);
    }

    public Task<UserGamificationSummary?> GetSummaryByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Set<UserGamificationSummary>().AsNoTracking()
            .FirstOrDefaultAsync(s => s.UserId == userId, cancellationToken);
    }

    public void AddSummary(UserGamificationSummary summary)
    {
        dbContext.Set<UserGamificationSummary>().Add(summary);
    }

    public void AddLedgerEntry(ReputationLedger ledgerEntry)
    {
        dbContext.Set<ReputationLedger>().Add(ledgerEntry);
    }

    public async Task<IReadOnlyList<Badge>> GetActiveAutomaticBadgesAsync(
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Set<Badge>()
            .AsNoTracking()
            .Where(b => b.IsActive && b.ConditionType != BadgeConditionType.ManualOrMission)
            .ToListAsync(cancellationToken);
    }

    public async Task<HashSet<Guid>> GetUnlockedBadgeIdsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var ids = await dbContext.Set<UserBadge>()
            .AsNoTracking()
            .Where(ub => ub.UserId == userId)
            .Select(ub => ub.BadgeId)
            .ToListAsync(cancellationToken);

        return [.. ids];
    }

    public Task<bool> UserHasBadgeAsync(
        Guid userId,
        Guid badgeId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Set<UserBadge>()
            .AnyAsync(ub => ub.UserId == userId && ub.BadgeId == badgeId, cancellationToken);
    }

    public void AddUserBadge(UserBadge userBadge)
    {
        dbContext.Set<UserBadge>().Add(userBadge);
    }

    public async Task<IReadOnlyList<Mission>> GetActiveMissionsByEventAsync(
        ReputationEventType eventType,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Set<Mission>()
            .AsNoTracking()
            .Where(m => m.IsActive && m.TriggerEventType == eventType)
            .ToListAsync(cancellationToken);
    }

    public Task<Mission?> GetMissionByIdAsync(
        Guid missionId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Set<Mission>()
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == missionId, cancellationToken);
    }

    public async Task<UserMissionProgress?> GetMissionProgressForUpdateAsync(
        Guid userId,
        Guid missionId,
        string periodKey,
        CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM user_mission_progress WHERE user_id = {userId} AND mission_id = {missionId} AND period_key = {periodKey} FOR UPDATE",
            cancellationToken);

        return await dbContext.Set<UserMissionProgress>()
            .FirstOrDefaultAsync(
                p => p.UserId == userId && p.MissionId == missionId && p.PeriodKey == periodKey,
                cancellationToken);
    }

    public void AddMissionProgress(UserMissionProgress progress)
    {
        dbContext.Set<UserMissionProgress>().Add(progress);
    }
}
