using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Results;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Ekip.Infrastructure.Security.OAuth;

internal sealed class GoogleOAuthTokenValidator : IOAuthTokenValidator, IDisposable
{
    private const string DeterministicTokenPrefix = "google-test:";
    private static readonly TimeSpan MinJwksRefreshInterval = TimeSpan.FromMinutes(1);

    private readonly OAuthOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<GoogleOAuthTokenValidator> _logger;
    private readonly HttpClient _httpClient;
    private readonly JsonWebTokenHandler _tokenHandler = new();
    private readonly SemaphoreSlim _jwksLock = new(1, 1);

    private IReadOnlyList<SecurityKey>? _cachedKeys;
    private DateTime _cachedAtUtc = DateTime.MinValue;
    private DateTime _cacheExpiresAtUtc = DateTime.MinValue;

    public TimeSpan RegistrationTokenTtl { get; }

    public GoogleOAuthTokenValidator(
        OAuthOptions options,
        TimeProvider timeProvider,
        ILogger<GoogleOAuthTokenValidator> logger)
    {
        _options = options;
        _timeProvider = timeProvider;
        _logger = logger;
        RegistrationTokenTtl = TimeSpan.FromMinutes(options.RegistrationTokenExpirationMinutes);

        var handler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(2)
        };

        _httpClient = new HttpClient(handler, disposeHandler: true)
        {
            Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds)
        };
    }

    public async Task<Result<VerifiedOAuthIdentityDto>> ValidateIdTokenAsync(
        OAuthProvider provider,
        string idToken,
        CancellationToken cancellationToken = default)
    {
        if (provider != OAuthProvider.Google)
            return AuthErrors.InvalidOAuthProvider;

        if (string.IsNullOrWhiteSpace(idToken) || idToken.Trim().Length > 8192)
            return AuthErrors.InvalidOAuthIdToken;

        var trimmedToken = idToken.Trim();

        if (_options.GoogleValidationMode == OAuthValidationMode.Deterministic)
            return ValidateDeterministicToken(trimmedToken);

        return await ValidateGoogleJwksTokenAsync(trimmedToken, cancellationToken);
    }

    private static Result<VerifiedOAuthIdentityDto> ValidateDeterministicToken(string token)
    {
        if (!token.StartsWith(DeterministicTokenPrefix, StringComparison.Ordinal))
            return AuthErrors.OAuthTokenVerificationFailed;

        // Format: google-test:<subId>|<email>|<emailVerified>|<firstName>|<lastName>
        var payload = token[DeterministicTokenPrefix.Length..];
        var parts = payload.Split('|');
        if (parts.Length < 1 || string.IsNullOrWhiteSpace(parts[0]))
            return AuthErrors.OAuthTokenVerificationFailed;

        var sub = parts[0].Trim();
        var email = parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1]) ? parts[1].Trim() : null;
        var emailVerified = parts.Length > 2 && bool.TryParse(parts[2].Trim(), out var parsedVerified) && parsedVerified;
        var firstName = parts.Length > 3 && !string.IsNullOrWhiteSpace(parts[3]) ? parts[3].Trim() : null;
        var lastName = parts.Length > 4 && !string.IsNullOrWhiteSpace(parts[4]) ? parts[4].Trim() : null;

        return new VerifiedOAuthIdentityDto(
            Provider: OAuthProvider.Google,
            ProviderUserId: sub,
            Email: email,
            EmailVerified: emailVerified,
            FirstName: firstName,
            LastName: lastName);
    }

    private async Task<Result<VerifiedOAuthIdentityDto>> ValidateGoogleJwksTokenAsync(
        string idToken,
        CancellationToken cancellationToken)
    {
        var keysResult = await GetSigningKeysAsync(forceRefresh: false, cancellationToken);
        if (keysResult.IsFailure)
            return keysResult.Error;

        var validationResult = await ValidateWithKeysAsync(idToken, keysResult.Value);

        if (!validationResult.IsValid && CanForceRefreshJwks())
        {
            var refreshedKeys = await GetSigningKeysAsync(forceRefresh: true, cancellationToken);
            if (refreshedKeys.IsSuccess)
                validationResult = await ValidateWithKeysAsync(idToken, refreshedKeys.Value);
        }

        if (!validationResult.IsValid)
            return AuthErrors.OAuthTokenVerificationFailed;

        var claims = validationResult.Claims;

        var sub = TryGetStringClaim(claims, JwtRegisteredClaimNames.Sub);
        if (string.IsNullOrWhiteSpace(sub))
            return AuthErrors.OAuthTokenVerificationFailed;

        var email = TryGetStringClaim(claims, JwtRegisteredClaimNames.Email);
        var emailVerified = TryGetBoolClaim(claims, "email_verified");
        var firstName = TryGetStringClaim(claims, JwtRegisteredClaimNames.GivenName);
        var lastName = TryGetStringClaim(claims, JwtRegisteredClaimNames.FamilyName);

        return new VerifiedOAuthIdentityDto(
            Provider: OAuthProvider.Google,
            ProviderUserId: sub,
            Email: email,
            EmailVerified: emailVerified,
            FirstName: firstName,
            LastName: lastName);
    }

    private Task<TokenValidationResult> ValidateWithKeysAsync(
        string idToken,
        IReadOnlyList<SecurityKey> signingKeys)
    {
        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuers = _options.GoogleValidIssuers,
            ValidateAudience = true,
            ValidAudiences = _options.GoogleAllowedClientIds,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKeys = signingKeys,
            ClockSkew = TimeSpan.FromMinutes(1)
        };

        return _tokenHandler.ValidateTokenAsync(idToken, parameters);
    }

    private bool CanForceRefreshJwks()
    {
        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        return utcNow - _cachedAtUtc >= MinJwksRefreshInterval;
    }

    private async Task<Result<IReadOnlyList<SecurityKey>>> GetSigningKeysAsync(
        bool forceRefresh,
        CancellationToken cancellationToken)
    {
        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        if (!forceRefresh && _cachedKeys is not null && utcNow < _cacheExpiresAtUtc)
            return Result.Success(_cachedKeys);

        await _jwksLock.WaitAsync(cancellationToken);
        try
        {
            utcNow = _timeProvider.GetUtcNow().UtcDateTime;
            if (!forceRefresh && _cachedKeys is not null && utcNow < _cacheExpiresAtUtc)
                return Result.Success(_cachedKeys);

            using var response = await _httpClient.GetAsync(_options.GoogleJwksUri, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Failed to fetch Google JWKS from '{Uri}'. HTTP {StatusCode}.",
                    _options.GoogleJwksUri,
                    (int)response.StatusCode);

                return _cachedKeys is not null
                    ? Result.Success(_cachedKeys)
                    : AuthErrors.OAuthProviderUnavailable;
            }

            var jwksJson = await response.Content.ReadAsStringAsync(cancellationToken);
            var keySet = new JsonWebKeySet(jwksJson);
            IReadOnlyList<SecurityKey> keys = keySet.GetSigningKeys().ToList();

            if (keys.Count == 0)
                return AuthErrors.OAuthProviderUnavailable;

            _cachedKeys = keys;
            _cachedAtUtc = utcNow;
            _cacheExpiresAtUtc = utcNow.AddMinutes(_options.JwksCacheMinutes);

            return Result.Success(keys);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception while fetching Google JWKS.");
            return _cachedKeys is not null
                ? Result.Success(_cachedKeys)
                : AuthErrors.OAuthProviderUnavailable;
        }
        finally
        {
            _jwksLock.Release();
        }
    }

    private static string? TryGetStringClaim(IDictionary<string, object> claims, string key)
    {
        if (!claims.TryGetValue(key, out var raw) || raw is null)
            return null;

        var value = raw.ToString()?.Trim();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static bool TryGetBoolClaim(IDictionary<string, object> claims, string key)
    {
        if (!claims.TryGetValue(key, out var raw) || raw is null)
            return false;

        if (raw is bool b)
            return b;

        return bool.TryParse(raw.ToString(), out var parsed) && parsed;
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        _jwksLock.Dispose();
    }
}