using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Ekip;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Ekip.Commands.LeaveEkip;

internal sealed class LeaveEkipCommandHandler(
    IEkipRepository ekipRepository,
    IEkipMemberRepository ekipMemberRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<LeaveEkipCommand>
{
    public async Task<Result> Handle(
        LeaveEkipCommand request,
        CancellationToken cancellationToken)
    {
        return await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var ekip = await ekipRepository.GetForUpdateAsync(request.EkipId, ct);
            if (ekip is null)
                return EkipErrors.EkipNotFound;

            var member = await ekipMemberRepository.GetByEkipAndUserIdAsync(request.EkipId, request.UserId, ct);
            if (member is null)
                return EkipErrors.MemberNotFound;

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            var leaveResult = member.Leave(ekip.JoinDeadlineUtc, utcNow);
            if (leaveResult.IsFailure)
                return leaveResult.Error;

            var decrementResult = ekip.DecrementApprovedMembers(1, utcNow);
            if (decrementResult.IsFailure)
                return decrementResult.Error;

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);
    }
}