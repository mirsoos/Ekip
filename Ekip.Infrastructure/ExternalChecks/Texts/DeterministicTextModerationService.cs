using Ekip.Application.DTOs.AI;
using Ekip.Application.Interfaces;

namespace Ekip.Infrastructure.ExternalChecks.Text;

internal sealed class DeterministicTextModerationService(
    Microsoft.Extensions.Options.IOptions<TextModerationOptions> optionsAccessor) : ITextModerationService
{
    private readonly TextModerationOptions _options = optionsAccessor.Value;

    public TextModerationThresholdsDto Thresholds { get; } =
        new(optionsAccessor.Value.ApproveThreshold, optionsAccessor.Value.RejectThreshold);

    public Task<TextModerationResultDto> ScanTextAsync(
        string text,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var normalized = OpenAiCompatibleTextModerationService.NormalizeText(text);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return Task.FromResult(new TextModerationResultDto(
                IsSuccess: true,
                ToxicityScore: 0m,
                BlockedByLocalRule: false,
                Reason: null,
                ErrorMessage: null));
        }

        if (OpenAiCompatibleTextModerationService.HasExcessiveLinks(normalized))
        {
            return Task.FromResult(new TextModerationResultDto(
                IsSuccess: true,
                ToxicityScore: 1m,
                BlockedByLocalRule: true,
                Reason: "excessive_links",
                ErrorMessage: null));
        }

        if (normalized.Contains("toxic-fail", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(new TextModerationResultDto(
                IsSuccess: false,
                ToxicityScore: null,
                BlockedByLocalRule: false,
                Reason: null,
                ErrorMessage: "Simulated text moderation failure."));
        }

        if (normalized.Contains("toxic-reject", StringComparison.OrdinalIgnoreCase))
        {
            var score = Math.Min(1m, _options.RejectThreshold + 0.15m);
            return Task.FromResult(new TextModerationResultDto(
                IsSuccess: true,
                ToxicityScore: decimal.Round(score, 4, MidpointRounding.AwayFromZero),
                BlockedByLocalRule: false,
                Reason: "harassment",
                ErrorMessage: null));
        }

        if (normalized.Contains("toxic-escalate", StringComparison.OrdinalIgnoreCase))
        {
            var score = (_options.ApproveThreshold + _options.RejectThreshold) / 2m;
            return Task.FromResult(new TextModerationResultDto(
                IsSuccess: true,
                ToxicityScore: decimal.Round(score, 4, MidpointRounding.AwayFromZero),
                BlockedByLocalRule: false,
                Reason: "borderline_content",
                ErrorMessage: null));
        }

        var safeScore = Math.Max(0m, _options.ApproveThreshold / 4m);
        return Task.FromResult(new TextModerationResultDto(
            IsSuccess: true,
            ToxicityScore: decimal.Round(safeScore, 4, MidpointRounding.AwayFromZero),
            BlockedByLocalRule: false,
            Reason: null,
            ErrorMessage: null));
    }
}