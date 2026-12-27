using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Billing;
using Ekip.Application.Interfaces.Queries.Billing;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Billing.Queries.GetSubscriptionPlans;

internal sealed class GetSubscriptionPlansQueryHandler(
    IBillingQueries billingQueries) : IQueryHandler<GetSubscriptionPlansQuery, IReadOnlyList<SubscriptionPlanDto>>
{
    public async Task<Result<IReadOnlyList<SubscriptionPlanDto>>> Handle(
        GetSubscriptionPlansQuery request,
        CancellationToken cancellationToken)
    {
        var plans = await billingQueries.GetActiveSubscriptionPlansAsync(cancellationToken);
        return Result<IReadOnlyList<SubscriptionPlanDto>>.Success(plans);
    }
}