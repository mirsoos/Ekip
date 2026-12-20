namespace Ekip.Application.DTOs.AI;
public sealed record TextModerationResultDto(
    bool IsSuccess,
    decimal? ToxicityScore,
    bool BlockedByLocalRule,
    string? Reason,
    string? ErrorMessage);