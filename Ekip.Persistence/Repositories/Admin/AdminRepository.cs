using Ekip.Application.Interfaces.Repositories.Admin;
using Ekip.Domain.Entities.Admin;
using Ekip.Domain.Enums.User;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Persistence.Repositories.Admin;

internal sealed class AdminRepository(EkipDbContext dbContext) : IAdminRepository
{
    public Task<AdminAccount?> GetByIdAsync(
        Guid adminId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.AdminAccounts
            .FirstOrDefaultAsync(a => a.Id == adminId, cancellationToken);
    }

    public async Task<AdminAccount?> GetByIdForUpdateAsync(
        Guid adminId,
        CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM admin_account WHERE id = {adminId} AND is_deleted = FALSE FOR UPDATE",
            cancellationToken);

        return await dbContext.AdminAccounts
            .FirstOrDefaultAsync(a => a.Id == adminId, cancellationToken);
    }

    public async Task<AdminAccount?> GetByUserNameForUpdateAsync(
        string userName,
        CancellationToken cancellationToken = default)
    {
        var normalized = userName.Trim().ToLowerInvariant();

        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM admin_account WHERE user_name = {normalized} AND is_deleted = FALSE FOR UPDATE",
            cancellationToken);

        return await dbContext.AdminAccounts
            .FirstOrDefaultAsync(a => a.UserName == normalized, cancellationToken);
    }

    public Task<bool> IsUserNameTakenAsync(string userName, CancellationToken cancellationToken = default)
    {
        var normalized = userName.Trim().ToLowerInvariant();
        return dbContext.AdminAccounts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(a => a.UserName == normalized, cancellationToken);
    }

    public Task<bool> IsEmailTakenAsync(string email, CancellationToken cancellationToken = default)
    {
        var normalized = email.Trim().ToLowerInvariant();
        return dbContext.AdminAccounts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(a => a.Email == normalized, cancellationToken);
    }

    public void AddAdmin(AdminAccount admin)
    {
        dbContext.AdminAccounts.Add(admin);
    }

    public Task<AdminSession?> GetSessionByIdAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.AdminSessions
            .FirstOrDefaultAsync(s => s.Id == sessionId, cancellationToken);
    }

    public async Task<AdminSession?> GetSessionByRefreshTokenHashForUpdateAsync(
        string refreshTokenHash,
        CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM admin_session WHERE refresh_token_hash = {refreshTokenHash} FOR UPDATE",
            cancellationToken);

        return await dbContext.AdminSessions
            .FirstOrDefaultAsync(s => s.RefreshTokenHash == refreshTokenHash, cancellationToken);
    }

    public Task<AdminSession?> GetSessionByPreviousRefreshTokenHashAsync(
        string previousRefreshTokenHash,
        CancellationToken cancellationToken = default)
    {
        return dbContext.AdminSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.PreviousRefreshTokenHash == previousRefreshTokenHash, cancellationToken);
    }

    public Task<int> RevokeAllActiveSessionsByAdminIdAsync(
        Guid adminId,
        SessionRevokeReason reason,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        return dbContext.AdminSessions
            .Where(s => s.AdminId == adminId && !s.IsRevoked)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(s => s.IsRevoked, true)
                .SetProperty(s => s.RevokedAtUtc, utcNow)
                .SetProperty(s => s.RevokedReason, reason)
                .SetProperty(s => s.TokenVersion, s => s.TokenVersion + 1)
                .SetProperty(s => s.UpdatedAtUtc, utcNow),
                cancellationToken);
    }

    public void AddSession(AdminSession session)
    {
        dbContext.AdminSessions.Add(session);
    }

    public void AddAuditLog(AdminAuditLog auditLog)
    {
        dbContext.AdminAuditLogs.Add(auditLog);
    }
}