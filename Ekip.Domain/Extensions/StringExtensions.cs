using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Ekip.Domain.Extensions;

public static partial class StringExtensions
{
    public const string CustomAppScheme = "ekip";

    private static readonly SearchValues<char> AllowedPromoCodeChars =
        SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_-");

    private static readonly SearchValues<char> AllowedSettingKeyChars =
        SearchValues.Create("abcdefghijklmnopqrstuvwxyz0123456789._-");

    private static readonly SearchValues<char> UpperAsciiLetters =
        SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZ");

    private static readonly SearchValues<char> AsciiDigits =
        SearchValues.Create("0123456789");

    private static readonly SearchValues<char> ForbiddenControlChars =
        SearchValues.Create("\r\n\t\0");

    public static bool IsValidPromoCodeFormat(this string? code)
    {
        if (string.IsNullOrEmpty(code))
            return false;

        return !code.AsSpan().ContainsAnyExcept(AllowedPromoCodeChars);
    }

    public static bool IsSafeDeepLink(this string? deepLink)
    {
        if (string.IsNullOrWhiteSpace(deepLink))
            return false;

        var span = deepLink.AsSpan();
        if (span.ContainsAny(ForbiddenControlChars))
            return false;

        if (span[0] == '/')
        {
            return span.Length == 1 || (span[1] != '/' && span[1] != '\\');
        }

        if (!Uri.TryCreate(deepLink, UriKind.Absolute, out var uri))
            return false;

        return string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(uri.Scheme, CustomAppScheme, StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex(@"^[A-Z0-9_]+$", RegexOptions.CultureInvariant)]
    private static partial Regex UpperCodePattern();

    public static bool TryNormalizeCode(
        this string? value,
        int minLength,
        int maxLength,
        [NotNullWhen(true)] out string? normalized)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minLength);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLength, minLength);

        if (string.IsNullOrWhiteSpace(value))
        {
            normalized = null;
            return false;
        }

        var candidate = value.Trim().ToUpperInvariant();
        if (candidate.Length < minLength
            || candidate.Length > maxLength
            || !UpperCodePattern().IsMatch(candidate))
        {
            normalized = null;
            return false;
        }

        normalized = candidate;
        return true;
    }

    public static bool TryNormalizeIsoCountryCode(
        this string? value,
        [NotNullWhen(true)] out string? normalized)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            normalized = null;
            return false;
        }

        var candidate = value.Trim().ToUpperInvariant();
        if (candidate.Length != 2 || candidate.AsSpan().ContainsAnyExcept(UpperAsciiLetters))
        {
            normalized = null;
            return false;
        }

        normalized = candidate;
        return true;
    }

    public static bool TryNormalizeCurrencyCode(
        this string? value,
        [NotNullWhen(true)] out string? normalized)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            normalized = null;
            return false;
        }

        var candidate = value.Trim().ToUpperInvariant();
        if (candidate.Length != 3 || candidate.AsSpan().ContainsAnyExcept(UpperAsciiLetters))
        {
            normalized = null;
            return false;
        }

        normalized = candidate;
        return true;
    }

    public static bool TryNormalizePhonePrefix(
        this string? value,
        [NotNullWhen(true)] out string? normalized)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            normalized = null;
            return false;
        }

        var candidate = value.Trim();
        var span = candidate.AsSpan();
        if (span.Length is < 2 or > 10 || span[0] != '+' || span[1..].ContainsAnyExcept(AsciiDigits))
        {
            normalized = null;
            return false;
        }

        normalized = candidate;
        return true;
    }

    public static bool TryNormalizeSettingKey(
        this string? value,
        [NotNullWhen(true)] out string? normalized)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            normalized = null;
            return false;
        }

        var candidate = value.Trim().ToLowerInvariant();
        if (candidate.Length is < 3 or > 150 ||
            candidate.AsSpan().ContainsAnyExcept(AllowedSettingKeyChars) ||
            candidate[0] == '.' ||
            candidate[^1] == '.')
        {
            normalized = null;
            return false;
        }

        normalized = candidate;
        return true;
    }

    public static bool IsNumericCode(this string? value, int minLength, int maxLength)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minLength);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLength, minLength);

        if (string.IsNullOrWhiteSpace(value))
            return false;

        var span = value.AsSpan().Trim();
        return span.Length >= minLength
            && span.Length <= maxLength
            && !span.ContainsAnyExcept(AsciiDigits);
    }
}