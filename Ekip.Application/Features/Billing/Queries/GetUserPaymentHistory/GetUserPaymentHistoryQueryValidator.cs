using Ekip.Application.Extensions;
using Ekip.Application.Helpers;
using Ekip.Domain.Errors.Billing;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Billing.Queries.GetUserPaymentHistory;

public sealed class GetUserPaymentHistoryQueryValidator : AbstractValidator<GetUserPaymentHistoryQuery>
{
    public GetUserPaymentHistoryQueryValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.Status)
            .IsInEnum()
            .WithError(BillingErrors.InvalidPaymentStateTransition)
            .When(x => x.Status.HasValue);

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 50)
            .WithError(BillingErrors.InvalidPageSize);

        RuleFor(x => x.Cursor)
            .Must(c => CursorCodec.TryDecodeId(c, out _))
            .WithError(BillingErrors.InvalidCursor)
            .When(x => !string.IsNullOrWhiteSpace(x.Cursor));
    }
}