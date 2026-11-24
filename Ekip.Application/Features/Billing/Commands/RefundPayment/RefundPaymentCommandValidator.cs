using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Billing;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Billing.Commands.RefundPayment;

public sealed class RefundPaymentCommandValidator : AbstractValidator<RefundPaymentCommand>
{
    public RefundPaymentCommandValidator()
    {
        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithError(UserErrors.InvalidIdempotencyKey);

        RuleFor(x => x.AdminId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.PaymentId)
            .NotEmpty()
            .WithError(BillingErrors.InvalidPaymentId);

        RuleFor(x => x.Description)
            .MaximumLength(500)
            .WithError(BillingErrors.InvalidDescription)
            .When(x => !string.IsNullOrWhiteSpace(x.Description));
    }
}