using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Support;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Errors.Support;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Support.Commands.ReplyToTicketByAdmin;

internal sealed class ReplyToTicketByAdminCommandHandler(
    ITicketRepository ticketRepository,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<ReplyToTicketByAdminCommand, Guid>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(15);

    public async Task<Result<Guid>> Handle(
        ReplyToTicketByAdminCommand request,
        CancellationToken cancellationToken)
    {
        var lockKey = RedisSchemaKey.TicketActionLock(request.TicketId);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return EkipErrors.CreationInProgress;

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync<Result<Guid>>(async ct =>
            {
                var ticket = await ticketRepository.GetForUpdateAsync(request.TicketId, ct);
                if (ticket is null)
                    return SupportErrors.TicketNotFound;

                var utcNow = timeProvider.GetUtcNow().UtcDateTime;

                var replyResult = ticket.AddAdminReply(
                    request.AdminId,
                    request.MessageText,
                    utcNow,
                    request.AttachmentAssetIds);

                if (replyResult.IsFailure)
                    return replyResult.Error;

                ticketRepository.AddMessage(replyResult.Value);

                await unitOfWork.SaveChangesAsync(ct);
                return replyResult.Value.Id;
            }, cancellationToken);
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }
}