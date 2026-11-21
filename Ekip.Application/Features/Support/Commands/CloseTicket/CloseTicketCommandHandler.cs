using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Support;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Errors.Support;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Support.Commands.CloseTicket;

internal sealed class CloseTicketCommandHandler(
    ITicketRepository ticketRepository,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<CloseTicketCommand>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(15);

    public async Task<Result> Handle(
        CloseTicketCommand request,
        CancellationToken cancellationToken)
    {
        var lockKey = RedisSchemaKey.TicketActionLock(request.TicketId);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return EkipErrors.CreationInProgress;

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync<Result>(async ct =>
            {
                var ticket = await ticketRepository.GetForUpdateAsync(request.TicketId, ct);
                if (ticket is null)
                    return SupportErrors.TicketNotFound;

                if (!request.IsAdmin && ticket.UserId != request.ActorId)
                    return SupportErrors.UnauthorizedTicketAccess;

                var utcNow = timeProvider.GetUtcNow().UtcDateTime;

                var closeResult = ticket.Close(utcNow);
                if (closeResult.IsFailure)
                    return closeResult.Error;

                await unitOfWork.SaveChangesAsync(ct);
                return Result.Success();
            }, cancellationToken);
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }
}