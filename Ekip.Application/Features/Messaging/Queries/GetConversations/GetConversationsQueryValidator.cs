using Ekip.Application.DTOs.Messaging;
using Ekip.Application.Extensions;
using Ekip.Application.Helpers;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Messaging.Queries.GetConversations;
public sealed class GetConversationsQueryValidator : AbstractValidator<GetConversationsQuery>
{
    public GetConversationsQueryValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 50)
            .WithError(EkipErrors.InvalidPageSize);

        RuleFor(x => x.Cursor)
          .Must(c => CursorCodec.TryDecodeComposite<ConversationListCursor>(c, out _))
          .WithError(EkipErrors.InvalidCursor)
          .When(x => !string.IsNullOrWhiteSpace(x.Cursor));
    }
}