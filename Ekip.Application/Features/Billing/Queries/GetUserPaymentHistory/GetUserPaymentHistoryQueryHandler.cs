using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Billing;
using Ekip.Application.Interfaces.Queries.Billing;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Billing.Queries.GetUserPaymentHistory;

internal sealed class GetUserPaymentHistoryQueryHandler(IBillingQueries billingQueries)
    : IQueryHandler<GetUserPaymentHistoryQuery, CursorPagedResult<PaymentTransactionDto>>
{
    public async Task<Result<CursorPagedResult<PaymentTransactionDto>>> Handle(
        GetUserPaymentHistoryQuery request,
        CancellationToken cancellationToken)
    {
        var page = await billingQueries.GetUserPaymentHistoryAsync(
            request.UserId,
            request.Status,
            request.Cursor,
            request.PageSize,
            cancellationToken);

        return page;
    }
}