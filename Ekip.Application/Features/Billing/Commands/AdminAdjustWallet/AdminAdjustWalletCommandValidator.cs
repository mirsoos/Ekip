using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Billing;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Billing.Commands.AdminAdjustWallet;

public sealed class AdminAdjustWalletCommandValidator : AbstractValidator<AdminAdjustWalletCommand>
{
    public AdminAdjustWalletCommandValidator()
    {
        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithError(UserErrors.InvalidIdempotencyKey);

        RuleFor(x => x.AdminId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.WalletId)
            .NotEmpty()
            .WithError(BillingErrors.InvalidWalletId);

        RuleFor(x => x.AmountDelta)
            .NotEqual(0m)
            .WithError(BillingErrors.InvalidAmount);

        RuleFor(x => x.Description)
            .NotEmpty()
            .MaximumLength(500)
            .WithError(BillingErrors.InvalidDescription);
    }
}