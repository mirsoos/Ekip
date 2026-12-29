namespace Ekip.Application.DTOs.Realtime;
public sealed record PushSendResultDto(
    bool IsSuccess,
    bool IsTokenUnregistered,
    string? ErrorMessage);