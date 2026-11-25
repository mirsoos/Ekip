using Ekip.Domain.Entities.Admin;
using Ekip.Domain.Enums.User;

namespace Ekip.Application.Interfaces.Repositories.Admin;

public interface IAdminRepository
{
    Task<AdminAccount?> GetByIdAsync(Guid adminId, CancellationToken cancellationToken = default);

    Task<AdminAccount?> GetByIdForUpdateAsync(Guid adminId, CancellationToken cancellationToken = default);

    Task<AdminAccount?> GetByUserNameForUpdateAsync(string userName, CancellationToken cancellationToken = default);

    Task<bool> IsUserNameTakenAsync(string userName, CancellationToken cancellationToken = default);

    Task<bool> IsEmailTakenAsync(string email, CancellationToken cancellationToken = default);

    void AddAdmin(AdminAccount admin);

    Task<AdminSession?> GetSessionByIdAsync(Guid sessionId, CancellationToken cancellationToken = default);

    Task<AdminSession?> GetSessionByRefreshTokenHashForUpdateAsync(
        string refreshTokenHash,
        CancellationToken cancellationToken = default);

    Task<AdminSession?> GetSessionByPreviousRefreshTokenHashAsync(
        string previousRefreshTokenHash,
        CancellationToken cancellationToken = default);

    Task<int> RevokeAllActiveSessionsByAdminIdAsync(
        Guid adminId,
        SessionRevokeReason reason,
        DateTime utcNow,
        CancellationToken cancellationToken = default);

    void AddSession(AdminSession session);

    void AddAuditLog(AdminAuditLog auditLog);
}