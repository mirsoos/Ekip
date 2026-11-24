using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Billing.Commands.ActivateWallet;

public sealed record ActivateWalletCommand(
    Guid UserId,
    Guid WalletId) : ICommand;