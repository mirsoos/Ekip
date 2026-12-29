using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Messaging.Commands.SetConversationTheme;

public sealed record SetConversationThemeCommand(
    Guid ConversationId,
    Guid ActorUserId,
    Guid? ThemeAssetId,
    bool ClearTheme) : ICommand;