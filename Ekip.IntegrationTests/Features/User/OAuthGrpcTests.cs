using Ekip.Api.Grpc.User;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Errors.User;
using Ekip.Infrastructure.Notifications;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ekip.IntegrationTests.Features.User;

[Collection("IntegrationTests")]
public sealed class OAuthGrpcTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task GoogleOAuth_NewUser_TwoStepRegistration_LoginAgain_And_ProtectLastLoginMethod()
    {
        await EnsureFreeTierSubscriptionPlanExistsAsync();

        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var googleSub = $"google-sub-new-{suffix}";
        var email = $"oauth_new_{suffix}@ekip.app";
        var idToken = $"google-test:{googleSub}|{email}|true|Sara|Rezaei";

        // 1. First login returns RequiresRegistration = true + prefill + RegistrationToken
        var firstLogin = await userClient.LoginWithOAuthAsync(new LoginWithOAuthGrpcRequest
        {
            Provider = (int)OAuthProvider.Google,
            IdToken = idToken,
            DeviceId = $"dev-oauth-1-{suffix}",
            DeviceType = (int)DeviceType.Android,
            DeviceName = "Pixel 9"
        });

        Assert.True(firstLogin.RequiresRegistration);
        Assert.Null(firstLogin.Tokens);
        Assert.True(firstLogin.HasRegistrationToken);
        Assert.NotNull(firstLogin.RegistrationTokenExpiresAtUtc);
        Assert.Equal(email, firstLogin.PrefillEmail);
        Assert.Equal("Sara", firstLogin.PrefillFirstName);
        Assert.Equal("Rezaei", firstLogin.PrefillLastName);

        // 2. Complete OAuth registration creates Account + Profile + Subscription + Gamification + Session
        var tokens = await userClient.CompleteOAuthRegistrationAsync(new CompleteOAuthRegistrationGrpcRequest
        {
            RegistrationToken = firstLogin.RegistrationToken,
            Username = $"oauth_user_{suffix}",
            FirstName = "Sara",
            LastName = "Rezaei",
            UserGender = (int)Gender.Female,
            BirthDate = "1998-05-15",
            DeviceId = $"dev-oauth-1-{suffix}",
            DeviceType = (int)DeviceType.Android,
            DeviceName = "Pixel 9"
        });

        Assert.False(string.IsNullOrWhiteSpace(tokens.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(tokens.RefreshToken));
        var userId = Guid.Parse(tokens.UserId);
        Assert.NotEqual(Guid.Empty, userId);

        // 3. Reusing the one-time RegistrationToken must fail
        var reuseEx = await Assert.ThrowsAsync<RpcException>(() =>
            userClient.CompleteOAuthRegistrationAsync(new CompleteOAuthRegistrationGrpcRequest
            {
                RegistrationToken = firstLogin.RegistrationToken,
                Username = $"oauth_user_2_{suffix}",
                FirstName = "Sara",
                LastName = "Rezaei",
                UserGender = (int)Gender.Female,
                BirthDate = "1998-05-15",
                DeviceId = $"dev-oauth-1-{suffix}",
                DeviceType = (int)DeviceType.Android
            }).ResponseAsync);
        AssertRpcError(reuseEx, StatusCode.Unauthenticated, AuthErrors.OAuthRegistrationTokenInvalidOrExpired.Code);

        // 4. Linked providers read via Dapper shows HasPassword = false & google linked
        var linked = await userClient.GetLinkedOAuthProvidersAsync(
            new GetLinkedOAuthProvidersGrpcRequest(),
            headers: AuthHeaders(tokens.AccessToken));

        Assert.False(linked.HasPassword);
        var googleEntry = Assert.Single(linked.Providers);
        Assert.Equal("google", googleEntry.Provider);
        Assert.Equal(email, googleEntry.Email);

        // 5. Cannot unlink the only remaining login method when user has no password
        var unlinkEx = await Assert.ThrowsAsync<RpcException>(() =>
            userClient.UnlinkOAuthProviderAsync(
                new UnlinkOAuthProviderGrpcRequest { Provider = (int)OAuthProvider.Google },
                headers: AuthHeaders(tokens.AccessToken)).ResponseAsync);
        AssertRpcError(unlinkEx, StatusCode.FailedPrecondition, UserErrors.CannotUnlinkLastLoginMethod.Code);

        // 6. Subsequent Google login from a second device signs in directly (GIN JSONB lookup)
        var secondLogin = await userClient.LoginWithOAuthAsync(new LoginWithOAuthGrpcRequest
        {
            Provider = (int)OAuthProvider.Google,
            IdToken = idToken,
            DeviceId = $"dev-oauth-2-{suffix}",
            DeviceType = (int)DeviceType.Ios,
            DeviceName = "iPhone 16"
        });

        Assert.False(secondLogin.RequiresRegistration);
        Assert.NotNull(secondLogin.Tokens);
        Assert.Equal(userId.ToString("D"), secondLogin.Tokens.UserId);
        Assert.False(string.IsNullOrWhiteSpace(secondLogin.Tokens.AccessToken));
    }

    [Fact]
    public async Task GoogleOAuth_VerifiedEmailMatchesExistingPasswordAccount_Should_AutoLink_And_AllowUnlink()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);

        var (userId, passwordToken) = await RegisterAndLoginTestUserAsync(userClient, "oauth_autolink");

        string existingEmail;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            existingEmail = (await db.UserAccounts.SingleAsync(u => u.Id == userId)).Email!.Value;
        }

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var idToken = $"google-test:google-sub-auto-{suffix}|{existingEmail}|true|Ali|Karimi";

        // Verified email matches existing active account -> auto-links and logs in directly
        var loginRes = await userClient.LoginWithOAuthAsync(new LoginWithOAuthGrpcRequest
        {
            Provider = (int)OAuthProvider.Google,
            IdToken = idToken,
            DeviceId = $"dev-auto-{suffix}",
            DeviceType = (int)DeviceType.Android
        });

        Assert.False(loginRes.RequiresRegistration);
        Assert.NotNull(loginRes.Tokens);
        Assert.Equal(userId.ToString("D"), loginRes.Tokens.UserId);

        // Verify HasPassword = true and google is linked
        var linked = await userClient.GetLinkedOAuthProvidersAsync(
            new GetLinkedOAuthProvidersGrpcRequest(),
            headers: AuthHeaders(passwordToken));

        Assert.True(linked.HasPassword);
        Assert.Single(linked.Providers, p => p.Provider == "google");

        // Unlinking succeeds because user has a password
        var unlinkRes = await userClient.UnlinkOAuthProviderAsync(
            new UnlinkOAuthProviderGrpcRequest { Provider = (int)OAuthProvider.Google },
            headers: AuthHeaders(passwordToken));
        Assert.True(unlinkRes.Success);

        var afterUnlink = await userClient.GetLinkedOAuthProvidersAsync(
            new GetLinkedOAuthProvidersGrpcRequest(),
            headers: AuthHeaders(passwordToken));
        Assert.Empty(afterUnlink.Providers);
    }

    [Fact]
    public async Task GoogleOAuth_UnverifiedEmailMatchingExistingAccount_Should_NotAutoLink()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);

        var (userId, _) = await RegisterAndLoginTestUserAsync(userClient, "oauth_unverified");

        string existingEmail;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            existingEmail = (await db.UserAccounts.SingleAsync(u => u.Id == userId)).Email!.Value;
        }

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var unverifiedToken = $"google-test:google-sub-unver-{suffix}|{existingEmail}|false|Test|User";

        var loginRes = await userClient.LoginWithOAuthAsync(new LoginWithOAuthGrpcRequest
        {
            Provider = (int)OAuthProvider.Google,
            IdToken = unverifiedToken,
            DeviceId = $"dev-unver-{suffix}",
            DeviceType = (int)DeviceType.Android
        });

        Assert.True(loginRes.RequiresRegistration);
        Assert.Null(loginRes.Tokens);
        Assert.True(loginRes.HasRegistrationToken);
    }

    [Fact]
    public async Task GoogleLoginRequiresSecondFactorBeforeLinkingVerifiedEmail()
    {
        using var channel = CreateGrpcChannel();
        var client = new UserGrpc.UserGrpcClient(channel);
        var (userId, access) = await RegisterAndLoginTestUserAsync(client, "mfa_google");
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
        var email = (await db.UserAccounts.AsNoTracking().SingleAsync(x => x.Id == userId)).Email!.Value;
        var store = Factory.Services.GetRequiredService<DeterministicOtpStore>();
        await client.RequestTwoFactorOtpAsync(new RequestTwoFactorOtpGrpcRequest
        {
            Channel = (int)OtpChannel.Email
        }, headers: AuthHeaders(access));
        Assert.True(store.TryGetLatest(OtpChannel.Email, OtpPurpose.TwoFactor, email, out var setup));
        await client.SetTwoFactorWithOtpAsync(new SetTwoFactorWithOtpGrpcRequest
        {
            Enable = true, Code = setup!
        }, headers: AuthHeaders(access));

        var login = await client.LoginWithOAuthAsync(new LoginWithOAuthGrpcRequest
        {
            Provider = (int)OAuthProvider.Google, DeviceId = "google-device", DeviceType = (int)DeviceType.Android,
            IdToken = $"google-test:sub-{Guid.NewGuid():N}|{email}|true|Test|Google"
        });
        Assert.False(login.RequiresRegistration);
        Assert.Null(login.Tokens);
        Assert.NotNull(login.TwoFactorChallenge);
        Assert.Empty((await client.GetLinkedOAuthProvidersAsync(
            new GetLinkedOAuthProvidersGrpcRequest(), headers: AuthHeaders(access))).Providers);

        Assert.True(store.TryGetLatest(OtpChannel.Email, OtpPurpose.TwoFactor, email, out var code));
        var tokens = await client.CompleteTwoFactorLoginAsync(new CompleteTwoFactorLoginGrpcRequest
        {
            ChallengeToken = login.TwoFactorChallenge.ChallengeToken, Code = code!, DeviceId = "google-device"
        });
        Assert.Equal(userId.ToString("D"), tokens.UserId);
        Assert.Single((await client.GetLinkedOAuthProvidersAsync(
            new GetLinkedOAuthProvidersGrpcRequest(), headers: AuthHeaders(tokens.AccessToken))).Providers);
    }

    [Fact]
    public async Task GoogleOAuth_LinkDuplicateAcrossUsers_And_InvalidTokens_Should_BeRejected()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);

        var (_, tokenA) = await RegisterAndLoginTestUserAsync(userClient, "oauth_link_a");
        var (_, tokenB) = await RegisterAndLoginTestUserAsync(userClient, "oauth_link_b");

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var googleTokenA = $"google-test:google-sub-link-{suffix}|link_{suffix}@ekip.app|true|User|A";
        var googleTokenOther = $"google-test:google-sub-link2-{suffix}|link2_{suffix}@ekip.app|true|User|A2";

        // 1. User A links Google
        var linkRes = await userClient.LinkOAuthProviderAsync(new LinkOAuthProviderGrpcRequest
        {
            Provider = (int)OAuthProvider.Google,
            IdToken = googleTokenA
        }, headers: AuthHeaders(tokenA));
        Assert.True(linkRes.Success);

        // 2. User A cannot link Google twice
        var dupSelfEx = await Assert.ThrowsAsync<RpcException>(() =>
            userClient.LinkOAuthProviderAsync(new LinkOAuthProviderGrpcRequest
            {
                Provider = (int)OAuthProvider.Google,
                IdToken = googleTokenOther
            }, headers: AuthHeaders(tokenA)).ResponseAsync);
        AssertRpcError(dupSelfEx, StatusCode.FailedPrecondition, UserErrors.OAuthProviderAlreadyLinked.Code);

        // 3. User B cannot link the same Google sub already linked to User A
        var dupOtherEx = await Assert.ThrowsAsync<RpcException>(() =>
            userClient.LinkOAuthProviderAsync(new LinkOAuthProviderGrpcRequest
            {
                Provider = (int)OAuthProvider.Google,
                IdToken = googleTokenA
            }, headers: AuthHeaders(tokenB)).ResponseAsync);
        AssertRpcError(dupOtherEx, StatusCode.FailedPrecondition, AuthErrors.OAuthAccountAlreadyLinkedToAnotherUser.Code);

        // 4. Invalid Google token rejected
        var invalidTokenEx = await Assert.ThrowsAsync<RpcException>(() =>
            userClient.LoginWithOAuthAsync(new LoginWithOAuthGrpcRequest
            {
                Provider = (int)OAuthProvider.Google,
                IdToken = "not-a-valid-google-token",
                DeviceId = $"dev-bad-{suffix}",
                DeviceType = (int)DeviceType.Android
            }).ResponseAsync);
        AssertRpcError(invalidTokenEx, StatusCode.Unauthenticated, AuthErrors.OAuthTokenVerificationFailed.Code);

        // 5. Link without authentication rejected
        var unauthEx = await Assert.ThrowsAsync<RpcException>(() =>
            userClient.LinkOAuthProviderAsync(new LinkOAuthProviderGrpcRequest
            {
                Provider = (int)OAuthProvider.Google,
                IdToken = googleTokenOther
            }).ResponseAsync);
        Assert.Equal(StatusCode.Unauthenticated, unauthEx.StatusCode);
    }

    [Fact]
    public async Task GoogleOAuth_BannedUser_Should_BeBlockedFromLoggingIn()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);

        var (userId, userToken) = await RegisterAndLoginTestUserAsync(userClient, "oauth_banned");

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var googleToken = $"google-test:google-sub-ban-{suffix}|ban_{suffix}@ekip.app|true|Ban|User";

        await userClient.LinkOAuthProviderAsync(new LinkOAuthProviderGrpcRequest
        {
            Provider = (int)OAuthProvider.Google,
            IdToken = googleToken
        }, headers: AuthHeaders(userToken));

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var account = await db.UserAccounts.SingleAsync(u => u.Id == userId);
            Assert.True(account.ChangeStatus(UserAccountStatus.Banned, DateTime.UtcNow).IsSuccess);
            await db.SaveChangesAsync();
        }

        var bannedEx = await Assert.ThrowsAsync<RpcException>(() =>
            userClient.LoginWithOAuthAsync(new LoginWithOAuthGrpcRequest
            {
                Provider = (int)OAuthProvider.Google,
                IdToken = googleToken,
                DeviceId = $"dev-ban-{suffix}",
                DeviceType = (int)DeviceType.Android
            }).ResponseAsync);
        AssertRpcError(bannedEx, StatusCode.PermissionDenied, AuthErrors.AccountBanned.Code);
    }
}