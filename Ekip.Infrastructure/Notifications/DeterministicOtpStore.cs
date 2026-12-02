using System.Collections.Concurrent;
using Ekip.Domain.Enums.User;

namespace Ekip.Infrastructure.Notifications;

public sealed class DeterministicOtpStore
{
    private readonly ConcurrentDictionary<string, string> _lastCodes = new(StringComparer.OrdinalIgnoreCase);

    public void Record(OtpChannel channel, OtpPurpose purpose, string target, string code)
    {
        var key = BuildKey(channel, purpose, target);
        _lastCodes[key] = code;
    }

    public bool TryGetLatest(OtpChannel channel, OtpPurpose purpose, string target, out string? code)
    {
        var key = BuildKey(channel, purpose, target);
        return _lastCodes.TryGetValue(key, out code);
    }

    private static string BuildKey(OtpChannel channel, OtpPurpose purpose, string target) =>
        $"{(int)channel}:{(int)purpose}:{target.Trim().ToLowerInvariant()}";
}