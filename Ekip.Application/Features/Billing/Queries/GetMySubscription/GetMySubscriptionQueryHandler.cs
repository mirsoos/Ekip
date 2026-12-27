using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Billing;
using Ekip.Application.Interfaces.Queries.Billing;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Billing.Queries.GetMySubscription;

internal sealed class GetMySubscriptionQueryHandler(
    IBillingQueries billingQueries,
    TimeProvider timeProvider) : IQueryHandler<GetMySubscriptionQuery, MySubscriptionResultDto>
{
    public async Task<Result<MySubscriptionResultDto>> Handle(
        GetMySubscriptionQuery request,
        CancellationToken cancellationToken)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var subscription = await billingQueries.GetUserSubscriptionAsync(request.UserId, utcNow, cancellationToken);

        return new MySubscriptionResultDto(subscription is not null, subscription);
    }
}