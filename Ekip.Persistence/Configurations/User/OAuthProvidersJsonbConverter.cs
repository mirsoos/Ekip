using System.Text.Json;
using System.Text.Json.Serialization;
using Ekip.Domain.ValueObjects.User;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Ekip.Persistence.Configurations.User;

internal static class OAuthProvidersJsonbConverter
{
    public const string ProviderJsonProperty = "provider";
    public const string ProviderUserIdJsonProperty = "providerUserId";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static readonly ValueConverter<IReadOnlyCollection<OAuthProviderLogin>, string> Converter =
        new(
            v => Serialize(v),
            v => Deserialize(v));

    public static readonly ValueComparer<IReadOnlyCollection<OAuthProviderLogin>> Comparer =
        new(
            (left, right) => AreEqual(left, right),
            v => ComputeHashCode(v),
            v => CreateSnapshot(v));

    private static string Serialize(IReadOnlyCollection<OAuthProviderLogin>? items)
    {
        if (items is null || items.Count == 0)
            return "[]";

        var payloads = new List<OAuthProviderPayload>(items.Count);
        foreach (var item in items)
        {
            payloads.Add(new OAuthProviderPayload
            {
                Provider = item.Provider,
                ProviderUserId = item.ProviderUserId,
                Email = item.Email,
                LinkedAtUtc = item.LinkedAtUtc
            });
        }

        return JsonSerializer.Serialize(payloads, JsonOptions);
    }

    private static IReadOnlyCollection<OAuthProviderLogin> Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new List<OAuthProviderLogin>();

        var payloads = JsonSerializer.Deserialize<List<OAuthProviderPayload>>(json, JsonOptions);
        if (payloads is null || payloads.Count == 0)
            return new List<OAuthProviderLogin>();

        var list = new List<OAuthProviderLogin>(payloads.Count);
        foreach (var item in payloads)
        {
            list.Add(OAuthProviderLogin.Rehydrate(
                item.Provider,
                item.ProviderUserId,
                item.Email,
                DateTime.SpecifyKind(item.LinkedAtUtc, DateTimeKind.Utc)));
        }

        return list;
    }

    private static bool AreEqual(
        IReadOnlyCollection<OAuthProviderLogin>? left,
        IReadOnlyCollection<OAuthProviderLogin>? right)
    {
        if (ReferenceEquals(left, right)) return true;
        if (left is null || right is null) return false;
        if (left.Count != right.Count) return false;
        return left.SequenceEqual(right);
    }

    private static int ComputeHashCode(IReadOnlyCollection<OAuthProviderLogin> items)
    {
        var hash = new HashCode();
        foreach (var item in items)
            hash.Add(item);
        return hash.ToHashCode();
    }

    private static IReadOnlyCollection<OAuthProviderLogin> CreateSnapshot(
        IReadOnlyCollection<OAuthProviderLogin> items) =>
        new List<OAuthProviderLogin>(items);

    private sealed class OAuthProviderPayload
    {
        [JsonPropertyName(ProviderJsonProperty)]
        public string Provider { get; init; } = string.Empty;

        [JsonPropertyName(ProviderUserIdJsonProperty)]
        public string ProviderUserId { get; init; } = string.Empty;

        [JsonPropertyName("email")]
        public string? Email { get; init; }

        [JsonPropertyName("linkedAtUtc")]
        public DateTime LinkedAtUtc { get; init; }
    }
}