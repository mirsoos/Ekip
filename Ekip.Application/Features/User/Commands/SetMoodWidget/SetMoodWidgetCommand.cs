using Ekip.Application.Contracts;

namespace Ekip.Application.Features.User.Commands.SetMoodWidget;

public sealed record SetMoodWidgetCommand(
    Guid UserId,
    string? MoodEmoji = null,
    string? MoodDescription = null,
    string? MoodColor = null,
    bool ClearMood = false) : ICommand;