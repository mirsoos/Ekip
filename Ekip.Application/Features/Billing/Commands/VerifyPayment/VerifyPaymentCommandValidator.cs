using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Billing;
using FluentValidation;

namespace Ekip.Application.Features.Billing.Commands.VerifyPayment;

public sealed class VerifyPaymentCommandValidator : AbstractValidator<VerifyPaymentCommand>
{
    public VerifyPaymentCommandValidator()
    {
        RuleFor(x => x.AuthorityOrToken)
            .NotEmpty()
            .MaximumLength(256)
            .WithError(BillingErrors.InvalidAuthorityOrToken);
    }
}