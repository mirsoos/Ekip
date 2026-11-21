using Ekip.Application.Extensions;
using Ekip.Domain.Entities.Support;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Errors.Support;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Support.Commands.CreateTicket;

public sealed class CreateTicketCommandValidator : AbstractValidator<CreateTicketCommand>
{
    public CreateTicketCommandValidator()
    {
        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithError(EkipErrors.InvalidIdempotencyKey);

        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.Subject)
            .NotEmpty()
            .MinimumLength(Ticket.MinSubjectLength)
            .MaximumLength(Ticket.MaxSubjectLength)
            .WithError(SupportErrors.InvalidSubject);

        RuleFor(x => x.Category)
            .IsInEnum()
            .WithError(SupportErrors.InvalidCategory);

        RuleFor(x => x.Priority)
            .IsInEnum()
            .WithError(SupportErrors.InvalidPriority);

        RuleFor(x => x.InitialMessageText)
            .NotEmpty()
            .MaximumLength(TicketMessage.MaxMessageLength)
            .WithError(SupportErrors.InvalidMessageText);

        When(x => x.AttachmentAssetIds is not null, () =>
        {
            RuleFor(x => x.AttachmentAssetIds!)
                .Must(list => list.All(id => id != Guid.Empty))
                .WithError(SupportErrors.InvalidAttachmentAssetId)
                .Must(list => list.Distinct().Count() <= TicketMessage.MaxAttachmentsCount)
                .WithError(SupportErrors.TooManyAttachments);
        });
    }
}