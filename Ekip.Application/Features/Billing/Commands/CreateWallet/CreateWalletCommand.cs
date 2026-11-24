using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Billing.Commands.CreateWallet;

public sealed record CreateWalletCommand(
    Guid UserId,
    string Currency,
    string? Label = null,
    bool IsDefault = false) : ICommand<Guid>;