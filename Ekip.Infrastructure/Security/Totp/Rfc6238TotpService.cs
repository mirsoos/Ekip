using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Ekip.Application.Interfaces;

namespace Ekip.Infrastructure.Security.Totp;

internal sealed class Rfc6238TotpService : ITotpService
{
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const int SecretSizeBytes = 20; // 160-bit RFC 4226 / 6238 standard
    private const int TimeStepSeconds = 30;
    private const int CodeDigits = 6;
    private const int AllowedDriftSteps = 1; // +-30s clock drift window

    public string GenerateSecret()
    {
        Span<byte> randomBytes = stackalloc byte[SecretSizeBytes];
        RandomNumberGenerator.Fill(randomBytes);
        return EncodeBase32(randomBytes);
    }

    public string BuildOtpAuthUri(string issuer, string accountEmail, string secret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(issuer);
        ArgumentException.ThrowIfNullOrWhiteSpace(accountEmail);
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);

        var encodedIssuer = Uri.EscapeDataString(issuer.Trim());
        var encodedAccount = Uri.EscapeDataString(accountEmail.Trim());
        var encodedSecret = Uri.EscapeDataString(secret.Trim());

        return $"otpauth://totp/{encodedIssuer}:{encodedAccount}?secret={encodedSecret}&issuer={encodedIssuer}&algorithm=SHA1&digits={CodeDigits}&period={TimeStepSeconds}";
    }

    public string ComputeCode(string secret, DateTime utcNow)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);

        var keyBytes = DecodeBase32(secret);
        var unixSeconds = new DateTimeOffset(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc)).ToUnixTimeSeconds();
        var counter = unixSeconds / TimeStepSeconds;

        return ComputeHotp(keyBytes, counter);
    }

    public bool VerifyCode(string secret, string code, DateTime utcNow)
    {
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(code))
            return false;

        var trimmedCode = code.Trim();
        if (trimmedCode.Length != CodeDigits)
            return false;

        byte[] keyBytes;
        try
        {
            keyBytes = DecodeBase32(secret);
        }
        catch (FormatException)
        {
            return false;
        }

        var unixSeconds = new DateTimeOffset(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc)).ToUnixTimeSeconds();
        var currentCounter = unixSeconds / TimeStepSeconds;

        Span<byte> providedBytes = stackalloc byte[CodeDigits];
        if (Encoding.ASCII.GetBytes(trimmedCode, providedBytes) != CodeDigits)
            return false;

        Span<byte> expectedBytes = stackalloc byte[CodeDigits];

        for (var offset = -AllowedDriftSteps; offset <= AllowedDriftSteps; offset++)
        {
            var candidate = ComputeHotp(keyBytes, currentCounter + offset);
            Encoding.ASCII.GetBytes(candidate, expectedBytes);

            if (CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes))
                return true;
        }

        return false;
    }

    private static string ComputeHotp(byte[] key, long counter)
    {
        Span<byte> counterBytes = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counterBytes, counter);

        Span<byte> hmac = stackalloc byte[HMACSHA1.HashSizeInBytes];
        HMACSHA1.HashData(key, counterBytes, hmac);

        var offset = hmac[^1] & 0x0F;
        var binaryCode =
            ((hmac[offset] & 0x7F) << 24) |
            ((hmac[offset + 1] & 0xFF) << 16) |
            ((hmac[offset + 2] & 0xFF) << 8) |
            (hmac[offset + 3] & 0xFF);

        var otp = binaryCode % 1_000_000;
        return otp.ToString("D6");
    }

    private static string EncodeBase32(ReadOnlySpan<byte> data)
    {
        var outputLength = (data.Length * 8 + 4) / 5;
        return string.Create(outputLength, data.ToArray(), static (chars, bytes) =>
        {
            var buffer = 0;
            var bitsLeft = 0;
            var index = 0;

            foreach (var b in bytes)
            {
                buffer = (buffer << 8) | b;
                bitsLeft += 8;

                while (bitsLeft >= 5)
                {
                    chars[index++] = Base32Alphabet[(buffer >> (bitsLeft - 5)) & 31];
                    bitsLeft -= 5;
                }
            }

            if (bitsLeft > 0)
            {
                chars[index] = Base32Alphabet[(buffer << (5 - bitsLeft)) & 31];
            }
        });
    }

    private static byte[] DecodeBase32(string input)
    {
        var cleaned = input.Trim().TrimEnd('=').ToUpperInvariant();
        if (cleaned.Length == 0)
            throw new FormatException("Empty Base32 secret.");

        var output = new byte[cleaned.Length * 5 / 8];
        var buffer = 0;
        var bitsLeft = 0;
        var outputIndex = 0;

        foreach (var c in cleaned)
        {
            var value = Base32Alphabet.IndexOf(c);
            if (value < 0)
                throw new FormatException($"Invalid Base32 character '{c}'.");

            buffer = (buffer << 5) | value;
            bitsLeft += 5;

            if (bitsLeft >= 8)
            {
                output[outputIndex++] = (byte)((buffer >> (bitsLeft - 8)) & 0xFF);
                bitsLeft -= 8;
            }
        }

        return output;
    }
}