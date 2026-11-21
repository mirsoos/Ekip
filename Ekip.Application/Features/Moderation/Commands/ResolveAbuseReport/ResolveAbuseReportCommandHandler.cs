using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Moderation;
using Ekip.Domain.Errors.Moderation;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Moderation.Commands.ResolveAbuseReport;

internal sealed class ResolveAbuseReportCommandHandler(
    IAbuseReportRepository abuseReportRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<ResolveAbuseReportCommand>
{
    public async Task<Result> Handle(
        ResolveAbuseReportCommand request,
        CancellationToken cancellationToken)
    {
        return await unitOfWork.ExecuteInTransactionAsync<Result>(async ct =>
        {
            var report = await abuseReportRepository.GetForUpdateAsync(request.ReportId, ct);
            if (report is null)
                return ModerationErrors.ReportNotFound;

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            var resolveResult = report.Resolve(
                request.AdminId,
                request.PenalizeTarget,
                request.AdminNote,
                utcNow);

            if (resolveResult.IsFailure)
                return resolveResult.Error;

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);
    }
}