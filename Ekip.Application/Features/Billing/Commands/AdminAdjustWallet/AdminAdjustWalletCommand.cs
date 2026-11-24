using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Billing.Commands.AdminAdjustWallet;

public sealed record AdminAdjustWalletCommand(
    Guid IdempotencyKey,
    Guid AdminId,
    Guid WalletId,
    decimal AmountDelta,
    string Description) : ICommand<decimal>;