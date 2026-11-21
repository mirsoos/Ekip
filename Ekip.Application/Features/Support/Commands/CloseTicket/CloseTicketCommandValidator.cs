using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Support;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Support.Commands.CloseTicket;

public sealed class CloseTicketCommandValidator : AbstractValidator<CloseTicketCommand>
{
    public CloseTicketCommandValidator()
    {
        RuleFor(x => x.TicketId)
            .NotEmpty()
            .WithError(SupportErrors.InvalidTicketId);

        RuleFor(x => x.ActorId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);
    }
}