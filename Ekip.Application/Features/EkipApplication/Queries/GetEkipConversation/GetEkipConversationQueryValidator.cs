using Ekip.Application.Extensions;
using Ekip.Domain.Errors.EkipApplication;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Messaging.Queries.GetEkipConversation;

public sealed class GetEkipConversationQueryValidator : AbstractValidator<GetEkipConversationQuery>
{
    public GetEkipConversationQueryValidator()
    {
        RuleFor(x => x.EkipId)
            .NotEmpty()
            .WithError(EkipApplicationErrors.InvalidEkipId);

        RuleFor(x => x.ViewerUserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);
    }
}