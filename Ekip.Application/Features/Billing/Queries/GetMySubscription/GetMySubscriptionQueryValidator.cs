using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Billing.Queries.GetMySubscription;

public sealed class GetMySubscriptionQueryValidator : AbstractValidator<GetMySubscriptionQuery>
{
    public GetMySubscriptionQueryValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);
    }
}