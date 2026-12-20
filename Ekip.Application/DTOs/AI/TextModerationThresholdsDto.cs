namespace Ekip.Application.DTOs.AI;
public sealed record TextModerationThresholdsDto(
    decimal ApproveThreshold,
    decimal RejectThreshold);