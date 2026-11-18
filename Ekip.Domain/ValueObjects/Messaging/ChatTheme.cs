using System.Text.Json.Serialization;
using Ekip.Domain.Errors.Messaging;
using Ekip.Domain.Results;

namespace Ekip.Domain.ValueObjects.Messaging;

public sealed record ChatTheme
{
    public Guid BackgroundAssetId { get; }
    public DateTime SetAtUtc { get; }

    [JsonConstructor]
    internal ChatTheme(Guid backgroundAssetId, DateTime setAtUtc)
    {
        BackgroundAssetId = backgroundAssetId;
        SetAtUtc = setAtUtc;
    }

    public static Result<ChatTheme> Create(Guid backgroundAssetId, DateTime utcNow)
    {
        if (backgroundAssetId == Guid.Empty)
            return MessagingErrors.InvalidThemeAssetId;

        return new ChatTheme(backgroundAssetId, utcNow);
    }
}