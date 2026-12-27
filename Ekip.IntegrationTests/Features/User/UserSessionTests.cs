using Ekip.Api.Grpc.User;
using Ekip.Application.Caching;
using Ekip.Application.Interfaces;
using Ekip.Domain.Enums.Notification;
using Ekip.Domain.Enums.User;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Xunit;

namespace Ekip.IntegrationTests.Features.User;

[Collection("IntegrationTests")]
public sealed class UserSessionTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    private const string DefaultPassword = "StrongPassword123!";

    private static Metadata AuthHeaders(string accessToken) =>
        new() { { "Authorization", $"Bearer {accessToken}" } };

    [Fact]
    public async Task Login_WithAllIdentifierTypes_ShouldIssueValidJwt_ReactivateSameDevice_AndSendNewDeviceNotification()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);

        await EnsureFreeTierSubscriptionPlanExistsAsync();

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var username = $"auth_user_{suffix}";
        var email = $"auth_{suffix}@ekip.app";
        var phoneNumber = $"+98912{Random.Shared.Next(1000000, 9999999)}";

        var registerResponse = await userClient.RegisterUserAsync(new RegisterUserGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Username = username,
            Password = DefaultPassword,
            FirstName = "Auth",
            LastName = "Tester",
            UserGender = (int)Gender.Male,
            BirthDate = "1996-03-10",
            Email = email,
            EmailVerificationToken = await VerifyContactAsync(userClient, OtpChannel.Email, email),
            PhoneVerificationToken = await VerifyContactAsync(userClient, OtpChannel.Sms, phoneNumber),
            PhoneNumber = phoneNumber
        });
        var userId = Guid.Parse(registerResponse.UserId);

        // 1. First login via Username on device-alpha
        var login1 = await userClient.LoginAsync(new LoginGrpcRequest
        {
            IdentifierType = (int)LoginIdentifierType.Username,
            Identifier = username,
            Password = DefaultPassword,
            DeviceId = "device-alpha",
            DeviceType = (int)DeviceType.Android,
            DeviceName = "Samsung Galaxy S24",
            AppVersion = "1.0.0",
            FcmPushToken = "fcm_token_alpha_1",
            IpAddress = "192.168.1.10"
        });

        Assert.Equal(userId.ToString("D"), login1.UserId);
        Assert.Equal(1, login1.TokenVersion);
        Assert.False(string.IsNullOrWhiteSpace(login1.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(login1.RefreshToken));

        var jwtHandler = new JsonWebTokenHandler();
        var jwt = jwtHandler.ReadJsonWebToken(login1.AccessToken);
        Assert.Equal(userId.ToString("D"), jwt.GetClaim(JwtRegisteredClaimNames.Sub).Value);
        Assert.Equal(login1.SessionId, jwt.GetClaim(JwtRegisteredClaimNames.Sid).Value);
        Assert.Equal("1", jwt.GetClaim("token_version").Value);
        Assert.True(Guid.TryParseExact(jwt.GetClaim(JwtRegisteredClaimNames.Jti).Value, "D", out _));
        Assert.Equal("Ekip.Api", jwt.Issuer);
        Assert.Contains("Ekip.Clients", jwt.Audiences);

        var lifetimeMinutes = (login1.AccessTokenExpiresAtUtc.ToDateTime() - jwt.IssuedAt).TotalMinutes;
        Assert.InRange(lifetimeMinutes, 14.5, 15.5);

        // Verify NewDeviceLogin notification via Outbox -> RabbitMQ -> Consumer
        var session1Id = Guid.Parse(login1.SessionId);
        var newDeviceNotifCreated = await WaitUntilAsync(async () =>
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            return await db.Notifications.AnyAsync(n =>
                n.RecipientId == userId &&
                n.Type == NotificationType.NewDeviceLogin &&
                n.ReferenceEntityId == session1Id);
        }, TimeSpan.FromSeconds(15));

        Assert.True(newDeviceNotifCreated, "Timed out waiting for NewDeviceLoginNotificationConsumer.");

        // 2. Re-login via Email on the SAME hardware DeviceId -> reactivates without duplicate row
        var login2 = await userClient.LoginAsync(new LoginGrpcRequest
        {
            IdentifierType = (int)LoginIdentifierType.Email,
            Identifier = email,
            Password = DefaultPassword,
            DeviceId = "device-alpha",
            DeviceType = (int)DeviceType.Android,
            DeviceName = "Samsung Galaxy S24 Ultra",
            AppVersion = "1.1.0",
            IpAddress = "192.168.1.11"
        });

        Assert.Equal(login1.SessionId, login2.SessionId);
        Assert.Equal(2, login2.TokenVersion);
        Assert.NotEqual(login1.RefreshToken, login2.RefreshToken);

        // 3. Login via PhoneNumber on a NEW device-beta
        var login3 = await userClient.LoginAsync(new LoginGrpcRequest
        {
            IdentifierType = (int)LoginIdentifierType.PhoneNumber,
            Identifier = phoneNumber,
            Password = DefaultPassword,
            DeviceId = "device-beta",
            DeviceType = (int)DeviceType.Ios,
            DeviceName = "iPhone 16 Pro",
            AppVersion = "1.1.0",
            FcmPushToken = "apns_token_beta_1",
            IpAddress = "10.0.0.5"
        });

        Assert.NotEqual(login1.SessionId, login3.SessionId);
        Assert.Equal(1, login3.TokenVersion);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var sessions = await db.UserDeviceSessions
                .AsNoTracking()
                .Where(s => s.UserId == userId)
                .ToListAsync();

            Assert.Equal(2, sessions.Count);
            var alpha = Assert.Single(sessions, s => s.DeviceId == "device-alpha");
            Assert.Equal("Samsung Galaxy S24 Ultra", alpha.DeviceName);
            Assert.Equal("fcm_token_alpha_1", alpha.FcmPushToken); // Preserved when null passed on re-login
        }
    }

    [Fact]
    public async Task RefreshToken_RtrRotation_And_TokenReuse_ViaRedis_ShouldRevokeAllSessions_AndSendSecurityAlert()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);

        var userId = await RegisterTestUserAsync(userClient, "rtr_redis");

        string username;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            username = (await db.UserAccounts.SingleAsync(u => u.Id == userId)).Username.Value;
        }

        var device1Login = await userClient.LoginAsync(new LoginGrpcRequest
        {
            IdentifierType = (int)LoginIdentifierType.Username,
            Identifier = username,
            Password = DefaultPassword,
            DeviceId = "rtr-device-1",
            DeviceType = (int)DeviceType.Android,
            FcmPushToken = "push-token-1"
        });

        var device2Login = await userClient.LoginAsync(new LoginGrpcRequest
        {
            IdentifierType = (int)LoginIdentifierType.Username,
            Identifier = username,
            Password = DefaultPassword,
            DeviceId = "rtr-device-2",
            DeviceType = (int)DeviceType.Web,
            FcmPushToken = "push-token-2"
        });

        // 1. Legitimate refresh on device 1
        var rotated = await userClient.RefreshTokenAsync(new RefreshTokenGrpcRequest
        {
            RefreshToken = device1Login.RefreshToken,
            IpAddress = "172.16.0.20"
        });

        Assert.Equal(device1Login.SessionId, rotated.SessionId);
        Assert.Equal(2, rotated.TokenVersion);
        Assert.NotEqual(device1Login.RefreshToken, rotated.RefreshToken);

        // 2. Simulate token theft: replay the OLD refresh token from device 1
        var reuseEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.RefreshTokenAsync(new RefreshTokenGrpcRequest
            {
                RefreshToken = device1Login.RefreshToken,
                IpAddress = "203.0.113.99"
            });
        });

        AssertRpcError(reuseEx, StatusCode.Unauthenticated, "AUTH.TOKEN_REUSE_DETECTED");

        // 3. Verify BOTH sessions are immediately revoked with TokenReuseDetected and push tokens cleared
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var sessions = await db.UserDeviceSessions
                .AsNoTracking()
                .Where(s => s.UserId == userId)
                .ToListAsync();

            Assert.Equal(2, sessions.Count);
            Assert.All(sessions, s =>
            {
                Assert.True(s.IsRevoked);
                Assert.Equal(SessionRevokeReason.TokenReuseDetected, s.RevokedReason);
                Assert.NotNull(s.RevokedAtUtc);
                Assert.Null(s.FcmPushToken);
            });
        }

        // 4. Both the newly rotated token on device 1 and the token on device 2 must now be rejected
        var device1NewTokenEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.RefreshTokenAsync(new RefreshTokenGrpcRequest
            {
                RefreshToken = rotated.RefreshToken
            });
        });
        AssertRpcError(device1NewTokenEx, StatusCode.Unauthenticated, "AUTH.SESSION_REVOKED");

        var device2TokenEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.RefreshTokenAsync(new RefreshTokenGrpcRequest
            {
                RefreshToken = device2Login.RefreshToken
            });
        });
        AssertRpcError(device2TokenEx, StatusCode.Unauthenticated, "AUTH.SESSION_REVOKED");

        // 5. Verify SecurityAlert notification via Outbox -> RabbitMQ -> TokenReuseDetectedNotificationConsumer
        var securityAlertCreated = await WaitUntilAsync(async () =>
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            return await db.Notifications.AnyAsync(n =>
                n.RecipientId == userId &&
                n.Type == NotificationType.SecurityAlert);
        }, TimeSpan.FromSeconds(15));

        Assert.True(securityAlertCreated, "Timed out waiting for TokenReuseDetectedNotificationConsumer.");
    }

    [Fact]
    public async Task RefreshToken_TokenReuse_WhenRedisKeyEvicted_ShouldFallbackToDatabasePreviousHash_AndRevokeAllSessions()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);

        var userId = await RegisterTestUserAsync(userClient, "rtr_dbfb");

        string username;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            username = (await db.UserAccounts.SingleAsync(u => u.Id == userId)).Username.Value;
        }

        var deviceA = await userClient.LoginAsync(new LoginGrpcRequest
        {
            IdentifierType = (int)LoginIdentifierType.Username,
            Identifier = username,
            Password = DefaultPassword,
            DeviceId = "fallback-device-a",
            DeviceType = (int)DeviceType.Ios
        });

        _ = await userClient.LoginAsync(new LoginGrpcRequest
        {
            IdentifierType = (int)LoginIdentifierType.Username,
            Identifier = username,
            Password = DefaultPassword,
            DeviceId = "fallback-device-b",
            DeviceType = (int)DeviceType.Desktop
        });

        _ = await userClient.RefreshTokenAsync(new RefreshTokenGrpcRequest
        {
            RefreshToken = deviceA.RefreshToken
        });

        // Simulate Redis eviction / restart by removing the cached used refresh token entry
        using (var scope = Factory.Services.CreateScope())
        {
            var tokenService = scope.ServiceProvider.GetRequiredService<ITokenService>();
            var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
            var oldHash = tokenService.HashRefreshToken(deviceA.RefreshToken);
            await cache.RemoveAsync(RedisSchemaKey.UsedRefreshToken(oldHash));
        }

        var reuseEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.RefreshTokenAsync(new RefreshTokenGrpcRequest
            {
                RefreshToken = deviceA.RefreshToken
            });
        });

        AssertRpcError(reuseEx, StatusCode.Unauthenticated, "AUTH.TOKEN_REUSE_DETECTED");

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var sessions = await db.UserDeviceSessions
                .AsNoTracking()
                .Where(s => s.UserId == userId)
                .ToListAsync();

            Assert.Equal(2, sessions.Count);
            Assert.All(sessions, s =>
            {
                Assert.True(s.IsRevoked);
                Assert.Equal(SessionRevokeReason.TokenReuseDetected, s.RevokedReason);
            });
        }
    }

    [Fact]
    public async Task AuthorizedEndpoints_Logout_RevokeSession_And_ActiveSessionsPagination_ShouldEnforceJwtAndOwnership()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);

        // 1. Calling protected RPCs without JWT must fail with Unauthenticated
        var noAuthSessionsEx = await Assert.ThrowsAsync<RpcException>(async () =>
            await userClient.GetUserActiveSessionsAsync(new GetUserActiveSessionsGrpcRequest { PageSize = 10 }));
        Assert.Equal(StatusCode.Unauthenticated, noAuthSessionsEx.StatusCode);

        var noAuthLogoutEx = await Assert.ThrowsAsync<RpcException>(async () =>
            await userClient.LogoutAsync(new LogoutGrpcRequest()));
        Assert.Equal(StatusCode.Unauthenticated, noAuthLogoutEx.StatusCode);

        var noAuthRevokeEx = await Assert.ThrowsAsync<RpcException>(async () =>
            await userClient.RevokeSessionAsync(new RevokeSessionGrpcRequest { SessionId = Guid.CreateVersion7().ToString("D") }));
        Assert.Equal(StatusCode.Unauthenticated, noAuthRevokeEx.StatusCode);

        // 2. Register two users and create 3 sessions for user 1 + 1 session for user 2
        var user1Id = await RegisterTestUserAsync(userClient, "sess_u1");
        var user2Id = await RegisterTestUserAsync(userClient, "sess_u2");

        string user1Name, user2Name;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            user1Name = (await db.UserAccounts.SingleAsync(u => u.Id == user1Id)).Username.Value;
            user2Name = (await db.UserAccounts.SingleAsync(u => u.Id == user2Id)).Username.Value;
        }

        var dev1 = await userClient.LoginAsync(new LoginGrpcRequest
        {
            IdentifierType = (int)LoginIdentifierType.Username,
            Identifier = user1Name,
            Password = DefaultPassword,
            DeviceId = "dev-1",
            DeviceType = (int)DeviceType.Android,
            FcmPushToken = "push-1"
        });
        await Task.Delay(25);

        var dev2 = await userClient.LoginAsync(new LoginGrpcRequest
        {
            IdentifierType = (int)LoginIdentifierType.Username,
            Identifier = user1Name,
            Password = DefaultPassword,
            DeviceId = "dev-2",
            DeviceType = (int)DeviceType.Ios,
            FcmPushToken = "push-2"
        });
        await Task.Delay(25);

        var dev3 = await userClient.LoginAsync(new LoginGrpcRequest
        {
            IdentifierType = (int)LoginIdentifierType.Username,
            Identifier = user1Name,
            Password = DefaultPassword,
            DeviceId = "dev-3",
            DeviceType = (int)DeviceType.Web,
            FcmPushToken = "push-3"
        });

        var user2Session = await userClient.LoginAsync(new LoginGrpcRequest
        {
            IdentifierType = (int)LoginIdentifierType.Username,
            Identifier = user2Name,
            Password = DefaultPassword,
            DeviceId = "u2-dev-1",
            DeviceType = (int)DeviceType.Desktop
        });

        // 3. Keyset pagination on GetUserActiveSessions (PageSize = 2)
        var page1 = await userClient.GetUserActiveSessionsAsync(
            new GetUserActiveSessionsGrpcRequest { PageSize = 2 },
            headers: AuthHeaders(dev1.AccessToken));

        Assert.Equal(2, page1.Items.Count);
        Assert.True(page1.HasMore);
        Assert.True(page1.HasNextCursor);

        var page2 = await userClient.GetUserActiveSessionsAsync(
            new GetUserActiveSessionsGrpcRequest { PageSize = 2, Cursor = page1.NextCursor },
            headers: AuthHeaders(dev1.AccessToken));

        Assert.Single(page2.Items);
        Assert.False(page2.HasMore);
        Assert.False(page2.HasNextCursor);

        var returnedOrder = page1.Items.Concat(page2.Items).Select(i => Guid.Parse(i.SessionId)).ToList();

        List<Guid> expectedOrder;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            expectedOrder = await db.UserDeviceSessions
                .AsNoTracking()
                .Where(s => s.UserId == user1Id && !s.IsRevoked)
                .OrderByDescending(s => s.LastActiveAtUtc)
                .ThenByDescending(s => s.Id)
                .Select(s => s.Id)
                .ToListAsync();
        }

        Assert.Equal(expectedOrder, returnedOrder);

        // 4. User 2 cannot revoke User 1's session
        var crossUserEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.RevokeSessionAsync(
                new RevokeSessionGrpcRequest { SessionId = dev2.SessionId },
                headers: AuthHeaders(user2Session.AccessToken));
        });
        AssertRpcError(crossUserEx, StatusCode.PermissionDenied, "AUTH.SESSION_ACCESS_DENIED");

        // 5. User 1 revokes dev-2 and logs out of dev-1
        var revokeResp = await userClient.RevokeSessionAsync(
            new RevokeSessionGrpcRequest { SessionId = dev2.SessionId },
            headers: AuthHeaders(dev1.AccessToken));
        Assert.True(revokeResp.Success);

        var logoutResp = await userClient.LogoutAsync(
            new LogoutGrpcRequest(),
            headers: AuthHeaders(dev1.AccessToken));
        Assert.True(logoutResp.Success);

        // 6. Verify only dev-3 remains active
        var remaining = await userClient.GetUserActiveSessionsAsync(
            new GetUserActiveSessionsGrpcRequest { PageSize = 10 },
            headers: AuthHeaders(dev3.AccessToken));

        var singleActive = Assert.Single(remaining.Items);
        Assert.Equal(dev3.SessionId, singleActive.SessionId);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var s1 = await db.UserDeviceSessions.AsNoTracking().SingleAsync(s => s.Id == Guid.Parse(dev1.SessionId));
            var s2 = await db.UserDeviceSessions.AsNoTracking().SingleAsync(s => s.Id == Guid.Parse(dev2.SessionId));

            Assert.Equal(SessionRevokeReason.UserLogout, s1.RevokedReason);
            Assert.Null(s1.FcmPushToken);

            Assert.Equal(SessionRevokeReason.UserRevokedSession, s2.RevokedReason);
            Assert.Null(s2.FcmPushToken);
        }
    }

    [Fact]
    public async Task Login_InvalidCredentials_And_AccountStatuses_ShouldEnforceSecurityPolicies()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);

        var userId = await RegisterTestUserAsync(userClient, "status_auth");

        string username;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            username = (await db.UserAccounts.SingleAsync(u => u.Id == userId)).Username.Value;
        }

        // Wrong password and non-existent user must return identical AUTH.INVALID_CREDENTIALS
        var wrongPasswordEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.LoginAsync(new LoginGrpcRequest
            {
                IdentifierType = (int)LoginIdentifierType.Username,
                Identifier = username,
                Password = "WrongPassword999!",
                DeviceId = "dev-sec",
                DeviceType = (int)DeviceType.Android
            });
        });
        AssertRpcError(wrongPasswordEx, StatusCode.Unauthenticated, "AUTH.INVALID_CREDENTIALS");

        var missingUserEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.LoginAsync(new LoginGrpcRequest
            {
                IdentifierType = (int)LoginIdentifierType.Username,
                Identifier = "non_existent_user_xyz",
                Password = DefaultPassword,
                DeviceId = "dev-sec",
                DeviceType = (int)DeviceType.Android
            });
        });
        AssertRpcError(missingUserEx, StatusCode.Unauthenticated, "AUTH.INVALID_CREDENTIALS");

        // ShadowBanned user MUST still be allowed to log in
        await SetAccountStatusAsync(userId, UserAccountStatus.ShadowBanned);
        var shadowLogin = await userClient.LoginAsync(new LoginGrpcRequest
        {
            IdentifierType = (int)LoginIdentifierType.Username,
            Identifier = username,
            Password = DefaultPassword,
            DeviceId = "dev-shadow",
            DeviceType = (int)DeviceType.Ios
        });
        Assert.Equal(userId.ToString("D"), shadowLogin.UserId);

        // Suspended user MUST be rejected on both Login and RefreshToken
        await SetAccountStatusAsync(userId, UserAccountStatus.Suspended);
        var suspendedLoginEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.LoginAsync(new LoginGrpcRequest
            {
                IdentifierType = (int)LoginIdentifierType.Username,
                Identifier = username,
                Password = DefaultPassword,
                DeviceId = "dev-shadow",
                DeviceType = (int)DeviceType.Ios
            });
        });
        AssertRpcError(suspendedLoginEx, StatusCode.PermissionDenied, "AUTH.ACCOUNT_SUSPENDED");

        var suspendedRefreshEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.RefreshTokenAsync(new RefreshTokenGrpcRequest
            {
                RefreshToken = shadowLogin.RefreshToken
            });
        });
        AssertRpcError(suspendedRefreshEx, StatusCode.PermissionDenied, "AUTH.ACCOUNT_SUSPENDED");

        // Banned user MUST be rejected with AUTH.ACCOUNT_BANNED
        await SetAccountStatusAsync(userId, UserAccountStatus.Banned);
        var bannedLoginEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.LoginAsync(new LoginGrpcRequest
            {
                IdentifierType = (int)LoginIdentifierType.Username,
                Identifier = username,
                Password = DefaultPassword,
                DeviceId = "dev-shadow",
                DeviceType = (int)DeviceType.Ios
            });
        });
        AssertRpcError(bannedLoginEx, StatusCode.PermissionDenied, "AUTH.ACCOUNT_BANNED");
    }

    private async Task SetAccountStatusAsync(Guid userId, UserAccountStatus status)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var account = await db.UserAccounts.SingleAsync(u => u.Id == userId);
        account.ChangeStatus(status, DateTime.UtcNow);
        await uow.SaveChangesAsync();
    }
}