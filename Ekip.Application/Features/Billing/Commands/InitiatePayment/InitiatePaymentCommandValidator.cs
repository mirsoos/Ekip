using Ekip.Application.Extensions;
using Ekip.Domain.Enums.Billing;
using Ekip.Domain.Errors.Billing;
using Ekip.Domain.Errors.Discount;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Billing.Commands.InitiatePayment;

public sealed class InitiatePaymentCommandValidator : AbstractValidator<InitiatePaymentCommand>
{
    public InitiatePaymentCommandValidator()
    {
        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithError(UserErrors.InvalidIdempotencyKey);

        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.Purpose)
            .IsInEnum()
            .WithError(BillingErrors.InvalidPaymentPurpose);

        RuleFor(x => x.ReferenceEntityId)
            .NotEmpty()
            .WithError(BillingErrors.InvalidReferenceEntityId);

        RuleFor(x => x.Gateway)
            .IsInEnum()
            .WithError(BillingErrors.InvalidPaymentGateway);

        RuleFor(x => x.WalletId)
            .Must(id => id is null || id != Guid.Empty)
            .WithError(BillingErrors.InvalidWalletId);

        RuleFor(x => x.TopUpAmount)
            .NotNull()
            .GreaterThan(0m)
            .WithError(BillingErrors.InvalidAmount)
            .When(x => x.Purpose == PaymentPurpose.WalletTopUp);

        RuleFor(x => x.RequestedWalletAmount)
            .GreaterThan(0m)
            .WithError(BillingErrors.InvalidAmount)
            .When(x => x.RequestedWalletAmount.HasValue);

        RuleFor(x => x.PromoCode)
            .MaximumLength(50)
            .WithError(DiscountErrors.InvalidPromoCode)
            .When(x => !string.IsNullOrWhiteSpace(x.PromoCode));
    }
}