using Ekip.Application.Extensions;
using Ekip.Domain.Entities.Support;
using Ekip.Domain.Errors.Support;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Support.Commands.ReplyToTicketByAdmin;

public sealed class ReplyToTicketByAdminCommandValidator : AbstractValidator<ReplyToTicketByAdminCommand>
{
    public ReplyToTicketByAdminCommandValidator()
    {
        RuleFor(x => x.TicketId)
            .NotEmpty()
            .WithError(SupportErrors.InvalidTicketId);

        RuleFor(x => x.AdminId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.MessageText)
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