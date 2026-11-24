using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Billing;
using Ekip.Application.Interfaces.Queries.Billing;
using Ekip.Domain.Errors.Billing;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Billing.Queries.GetWalletLedger;

internal sealed class GetWalletLedgerQueryHandler(IBillingQueries billingQueries)
    : IQueryHandler<GetWalletLedgerQuery, CursorPagedResult<WalletLedgerItemDto>>
{
    public async Task<Result<CursorPagedResult<WalletLedgerItemDto>>> Handle(
        GetWalletLedgerQuery request,
        CancellationToken cancellationToken)
    {
        var wallet = await billingQueries.GetWalletByIdAsync(
            request.WalletId,
            request.UserId,
            cancellationToken);

        if (wallet is null)
            return BillingErrors.WalletNotFound;

        var ledgerPage = await billingQueries.GetWalletLedgerAsync(
            request.WalletId,
            request.UserId,
            request.Cursor,
            request.PageSize,
            cancellationToken);

        return ledgerPage;
    }
}