using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Billing.Commands.DeactivateWallet;

public sealed record DeactivateWalletCommand(
    Guid UserId,
    Guid WalletId) : ICommand;  