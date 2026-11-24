using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Billing;

namespace Ekip.Application.Features.Billing.Queries.GetUserWallets;

public sealed record GetUserWalletsQuery(
    Guid UserId,
    bool IncludeInactive = false) : IQuery<IReadOnlyList<UserWalletDto>>;