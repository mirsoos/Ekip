namespace Ekip.Application.DTOs.User;
public sealed record MoodWidgetDto(
    string? MoodEmoji,
    string? MoodDescription,
    string? MoodColor,
    DateTime CreatedAtUtc);