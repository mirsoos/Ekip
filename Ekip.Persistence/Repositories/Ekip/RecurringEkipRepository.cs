using Ekip.Application.Interfaces.Repositories.Ekip;
using Ekip.Domain.Entities.Ekip;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Persistence.Repositories.Ekip;

internal sealed class RecurringEkipRepository(EkipDbContext dbContext) : IRecurringEkipRepository
{
    public void Add(RecurringEkip recurringEkip)
    {
        dbContext.Set<RecurringEkip>().Add(recurringEkip);
    }

    public Task<RecurringEkip?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<RecurringEkip>()
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
    }

    public async Task<RecurringEkip?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM recurring_ekip WHERE id = {id} FOR UPDATE",
            cancellationToken);

        return await dbContext.Set<RecurringEkip>()
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
    }
}