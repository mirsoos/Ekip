using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Messaging;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Messaging.Commands.SetConversationTheme;

public sealed class SetConversationThemeCommandValidator : AbstractValidator<SetConversationThemeCommand>
{
    public SetConversationThemeCommandValidator()
    {
        RuleFor(x => x.ConversationId)
            .NotEmpty()
            .WithError(MessagingErrors.InvalidConversationId);

        RuleFor(x => x.ActorUserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.ThemeAssetId)
            .NotNull()
            .WithError(MessagingErrors.InvalidThemeAssetId)
            .NotEqual(Guid.Empty)
            .WithError(MessagingErrors.InvalidThemeAssetId)
            .When(x => !x.ClearTheme);
    }
}