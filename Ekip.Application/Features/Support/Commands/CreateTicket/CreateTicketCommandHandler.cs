using Ekip.Application.Caching;
using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Support;
using Ekip.Domain.Entities.Support;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Support.Commands.CreateTicket;

internal sealed class CreateTicketCommandHandler(
    ITicketRepository ticketRepository,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<CreateTicketCommand, Guid>
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan ResultCacheTtl = TimeSpan.FromMinutes(10);

    public async Task<Result<Guid>> Handle(
        CreateTicketCommand request,
        CancellationToken cancellationToken)
    {
        var cacheKey = RedisSchemaKey.CreateTicketIdempotency(request.UserId, request.IdempotencyKey);
        var cached = await idempotencyService.GetCachedResultAsync(cacheKey, cancellationToken);
        if (Guid.TryParseExact(cached, "D", out var existingTicketId))
            return existingTicketId;

        var lockKey = RedisSchemaKey.CreateTicketLock(request.UserId, request.IdempotencyKey);
        var ownerToken = Guid.NewGuid().ToString("N");

        if (!await idempotencyService.TryAcquireLockAsync(lockKey, ownerToken, LockTtl, cancellationToken))
            return EkipErrors.CreationInProgress;

        try
        {
            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            var ticketResult = Ticket.Create(
                userId: request.UserId,
                subject: request.Subject,
                category: request.Category,
                priority: request.Priority,
                initialMessageText: request.InitialMessageText,
                utcNow: utcNow,
                attachmentAssetIds: request.AttachmentAssetIds);

            if (ticketResult.IsFailure)
                return ticketResult.Error;

            var ticket = ticketResult.Value;
            ticketRepository.Add(ticket);

            await unitOfWork.SaveChangesAsync(cancellationToken);

            await idempotencyService.SetCachedResultAsync(
                cacheKey,
                ticket.Id.ToString("D"),
                ResultCacheTtl,
                cancellationToken);

            return ticket.Id;
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(lockKey, ownerToken, CancellationToken.None);
        }
    }
}