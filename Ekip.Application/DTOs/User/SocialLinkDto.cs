namespace Ekip.Application.DTOs.User;
public sealed record SocialLinkDto(
    string Platform,
    string Url,
    DateTime LinkedAtUtc);