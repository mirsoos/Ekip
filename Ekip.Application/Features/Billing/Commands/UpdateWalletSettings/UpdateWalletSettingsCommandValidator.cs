using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Billing;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Billing.Commands.UpdateWalletSettings;

public sealed class UpdateWalletSettingsCommandValidator : AbstractValidator<UpdateWalletSettingsCommand>
{
    public UpdateWalletSettingsCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.WalletId)
            .NotEmpty()
            .WithError(BillingErrors.InvalidWalletId);

        RuleFor(x => x.Label)
            .MaximumLength(60)
            .WithError(BillingErrors.InvalidWalletLabel)
            .When(x => !string.IsNullOrWhiteSpace(x.Label));
    }
}