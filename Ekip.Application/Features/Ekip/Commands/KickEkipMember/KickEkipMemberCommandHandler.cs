using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Ekip;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Ekip.Commands.KickEkipMember;

internal sealed class KickEkipMemberCommandHandler(
    IEkipRepository ekipRepository,
    IEkipMemberRepository ekipMemberRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<KickEkipMemberCommand>
{
    public async Task<Result> Handle(
        KickEkipMemberCommand request,
        CancellationToken cancellationToken)
    {
        return await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var ekip = await ekipRepository.GetForUpdateAsync(request.EkipId, ct);
            if (ekip is null)
                return EkipErrors.EkipNotFound;

            if (ekip.CreatorId != request.HostUserId)
                return EkipErrors.UnauthorizedHostAction;

            var member = await ekipMemberRepository.GetByEkipAndUserIdAsync(request.EkipId, request.TargetUserId, ct);
            if (member is null)
                return EkipErrors.MemberNotFound;

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            var kickResult = member.Kick(request.HostUserId, request.Reason, utcNow);
            if (kickResult.IsFailure)
                return kickResult.Error;

            var decrementResult = ekip.DecrementApprovedMembers(1, utcNow);
            if (decrementResult.IsFailure)
                return decrementResult.Error;

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);
    }
}