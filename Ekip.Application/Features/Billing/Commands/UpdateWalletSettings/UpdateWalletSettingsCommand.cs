using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Billing.Commands.UpdateWalletSettings;

public sealed record UpdateWalletSettingsCommand(
    Guid UserId,
    Guid WalletId,
    PatchField<string?> Label,
    PatchField<bool> IsDefault) : ICommand;