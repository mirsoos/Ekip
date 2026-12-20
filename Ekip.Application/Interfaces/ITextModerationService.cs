using Ekip.Application.DTOs.AI;

namespace Ekip.Application.Interfaces;

public interface ITextModerationService
{
    TextModerationThresholdsDto Thresholds { get; }

    Task<TextModerationResultDto> ScanTextAsync(
        string text,
        CancellationToken cancellationToken = default);
}