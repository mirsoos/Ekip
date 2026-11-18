using Ekip.Application.Extensions;
using Ekip.Application.Helpers;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Errors.Messaging;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Messaging.Queries.GetConversationMessages;
public sealed class GetConversationMessagesQueryValidator : AbstractValidator<GetConversationMessagesQuery>
{
    public GetConversationMessagesQueryValidator()
    {
        RuleFor(x => x.ConversationId)
            .NotEmpty()
            .WithError(MessagingErrors.ConversationNotFound);

        RuleFor(x => x.ViewerUserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 50)
            .WithError(EkipErrors.InvalidPageSize);

        RuleFor(x => x.Cursor)
          .Must(c => CursorCodec.TryDecodeId(c, out _))
          .WithError(EkipErrors.InvalidCursor)
          .When(x => !string.IsNullOrWhiteSpace(x.Cursor));
    }
}