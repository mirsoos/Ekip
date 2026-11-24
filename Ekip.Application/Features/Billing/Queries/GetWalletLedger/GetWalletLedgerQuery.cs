using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Billing;

namespace Ekip.Application.Features.Billing.Queries.GetWalletLedger;

public sealed record GetWalletLedgerQuery(
    Guid UserId,
    Guid WalletId,
    string? Cursor = null,
    int PageSize = 20) : IQuery<CursorPagedResult<WalletLedgerItemDto>>;