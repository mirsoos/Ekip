using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Billing;
using Ekip.Application.Interfaces.Queries.Billing;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Billing.Queries.GetUserWallets;

internal sealed class GetUserWalletsQueryHandler(IBillingQueries billingQueries)
    : IQueryHandler<GetUserWalletsQuery, IReadOnlyList<UserWalletDto>>
{
    public async Task<Result<IReadOnlyList<UserWalletDto>>> Handle(
        GetUserWalletsQuery request,
        CancellationToken cancellationToken)
    {
        var wallets = await billingQueries.GetUserWalletsAsync(
            request.UserId,
            request.IncludeInactive,
            cancellationToken);

        return Result.Success(wallets);
    }
}