using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Billing;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Billing.Commands.ActivateWallet;

public sealed class ActivateWalletCommandValidator : AbstractValidator<ActivateWalletCommand>
{
    public ActivateWalletCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.WalletId)
            .NotEmpty()
            .WithError(BillingErrors.InvalidWalletId);
    }
}