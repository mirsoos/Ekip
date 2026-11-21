using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Support;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Support.Queries.GetTicketDetails;

public sealed class GetTicketDetailsQueryValidator : AbstractValidator<GetTicketDetailsQuery>
{
    public GetTicketDetailsQueryValidator()
    {
        RuleFor(x => x.TicketId)
            .NotEmpty()
            .WithError(SupportErrors.InvalidTicketId);

        RuleFor(x => x.ViewerId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);
    }
}