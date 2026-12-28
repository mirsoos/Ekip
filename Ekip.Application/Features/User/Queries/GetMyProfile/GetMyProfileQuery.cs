using Ekip.Application.Contracts;
using Ekip.Application.Interfaces.Queries.Billing;
using Ekip.Application.Interfaces.Queries.User;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Queries.GetMyProfile;

public sealed record PrivateDetails(string? Email, string? Phone, bool Completed, string? ActivePlan);
public sealed record GetMyProfileQuery(Guid UserId) : IQuery<PrivateDetails>;

internal sealed class GetMyProfileQueryHandler(IUserQueries users, IBillingQueries billing, TimeProvider clock)
    : IQueryHandler<GetMyProfileQuery, PrivateDetails>
{
    public async Task<Result<PrivateDetails>> Handle(GetMyProfileQuery request, CancellationToken ct)
    {
        var account = await users.GetAccountQueryByIdAsync(request.UserId, ct);
        if (account is null) return UserErrors.UserNotFound;
        var sub = await billing.GetUserSubscriptionAsync(request.UserId, clock.GetUtcNow().UtcDateTime, ct);
        return new PrivateDetails(account.Email, account.PhoneNumber, account.HasCompletedTour,
            sub is { IsActive: true } ? sub.PlanCode : null);
    }
}
