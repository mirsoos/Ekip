using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Billing;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Extensions;
using FluentValidation;

namespace Ekip.Application.Features.Billing.Commands.CreateWallet;

public sealed class CreateWalletCommandValidator : AbstractValidator<CreateWalletCommand>
{
    public CreateWalletCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.Currency)
            .Must(c => c.TryNormalizeCurrencyCode(out _))
            .WithError(BillingErrors.InvalidCurrency);

        RuleFor(x => x.Label)
            .MaximumLength(60)
            .WithError(BillingErrors.InvalidWalletLabel)
            .When(x => !string.IsNullOrWhiteSpace(x.Label));
    }
}