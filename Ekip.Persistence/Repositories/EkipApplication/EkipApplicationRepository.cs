using Ekip.Application.Interfaces.Repositories.EkipApplication;
using Ekip.Domain.Enums.EkipApplication;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Persistence.Repositories.EkipApplication;

internal sealed class EkipApplicationRepository(EkipDbContext dbContext) : IEkipApplicationRepository
{
    public void Add(Domain.Entities.EkipApplication.EkipApplication application)
    {
        dbContext.Set<Domain.Entities.EkipApplication.EkipApplication>().Add(application);
    }

    public Task<Domain.Entities.EkipApplication.EkipApplication?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<Domain.Entities.EkipApplication.EkipApplication>()
            .Include(a => a.Companions)
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
    }

    public Task<bool> HasActiveApplicationAsync(Guid applicantId, Guid ekipId, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<Domain.Entities.EkipApplication.EkipApplication>()
            .AnyAsync(a => a.ApplicantId == applicantId &&
                           a.EkipId == ekipId &&
                           (a.ApplicationStatus == EkipApplicationStatus.WaitingCompanionApproval ||
                            a.ApplicationStatus == EkipApplicationStatus.PendingHostApproval ||
                            a.ApplicationStatus == EkipApplicationStatus.Waitlisted ||
                            a.ApplicationStatus == EkipApplicationStatus.Approved),
                      cancellationToken);
    }

    public Task<int> GetWaitlistPositionAsync(Guid ekipId, DateTime createdAtUtc, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<Domain.Entities.EkipApplication.EkipApplication>()
            .CountAsync(a => a.EkipId == ekipId &&
                             a.ApplicationStatus == EkipApplicationStatus.Waitlisted &&
                             a.CreatedAtUtc <= createdAtUtc,
                        cancellationToken);
    }
}