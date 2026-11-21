using Ekip.Application.Interfaces.Repositories.Support;
using Ekip.Domain.Entities.Support;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Persistence.Repositories.Support;

internal sealed class TicketRepository(EkipDbContext dbContext) : ITicketRepository
{
    public void Add(Ticket ticket)
    {
        dbContext.Set<Ticket>().Add(ticket);
    }

    public void AddMessage(TicketMessage message)
    {
        dbContext.Set<TicketMessage>().Add(message);
    }

    public Task<Ticket?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<Ticket>()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
    }

    public Task<Ticket?> GetByIdWithMessagesAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return dbContext.Set<Ticket>()
            .Include(t => t.Messages.OrderBy(m => m.CreatedAtUtc))
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
    }

    public async Task<Ticket?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM ticket WHERE id = {id} FOR UPDATE",
            cancellationToken);

        return await dbContext.Set<Ticket>()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
    }
}