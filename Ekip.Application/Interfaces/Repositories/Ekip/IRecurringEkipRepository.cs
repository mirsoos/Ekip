using Ekip.Domain.Entities.Ekip;

namespace Ekip.Application.Interfaces.Repositories.Ekip;

public interface IRecurringEkipRepository
{
    void Add(RecurringEkip recurringEkip);

    Task<RecurringEkip?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<RecurringEkip?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default);
}