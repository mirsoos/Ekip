namespace Ekip.Infrastructure.Storage;

public sealed class MediaContextUploadRule
{
    public long MaxFileSizeBytes { get; init; }
    public IReadOnlySet<string> AllowedContentTypes { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
}