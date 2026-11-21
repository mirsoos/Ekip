using Ekip.Domain.Entities.Support;

namespace Ekip.Application.Interfaces.Repositories.Support;

public interface ITicketRepository
{
    void Add(Ticket ticket);
    void AddMessage(TicketMessage message);
    Task<Ticket?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Ticket?> GetByIdWithMessagesAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Ticket?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default);
}