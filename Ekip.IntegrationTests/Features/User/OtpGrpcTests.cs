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
public sealed class OtpGrpcTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task RegistrationRequiresMatchingProofForEveryContact()
    {
        await EnsureFreeTierSubscriptionPlanExistsAsync();
        using var channel = CreateGrpcChannel();
        var client = new UserGrpc.UserGrpcClient(channel);
        var name = $"proof_{Guid.NewGuid():N}";
        var request = new RegisterUserGrpcRequest
        {
            IdempotencyKey = Guid.NewGuid().ToString("D"), Username = name,
            FirstName = "Proof", LastName = "Test", BirthDate = "1995-08-03",
            Password = "StrongPassword123!", Email = $"{name}@ekip.app",
            PhoneNumber = $"+98913{Random.Shared.Next(1000000, 9999999)}"
        };
        async Task AssertRejected()
        {
            var ex = await Assert.ThrowsAsync<RpcException>(() => client.RegisterUserAsync(request).ResponseAsync);
            AssertRpcError(ex, StatusCode.InvalidArgument, AuthErrors.RegistrationProofInvalid.Code);
        }

        await AssertRejected();
        request.EmailVerificationToken = await VerifyContactAsync(client, OtpChannel.Email, request.Email);
        await AssertRejected();
        request.PhoneVerificationToken = request.EmailVerificationToken;
        await AssertRejected();
        request.PhoneVerificationToken = await VerifyContactAsync(client, OtpChannel.Sms, request.PhoneNumber);
        request.Email = $"other_{name}@ekip.app";
        await AssertRejected();
        request.Email = $"{name}@ekip.app";
        var check = new CheckUsernameAvailabilityGrpcRequest { Username = name.ToUpperInvariant() };
        Assert.True((await client.CheckUsernameAvailabilityAsync(check)).Available);
        var created = await client.RegisterUserAsync(request);
        Assert.Equal(created.UserId, (await client.RegisterUserAsync(request)).UserId);
        Assert.False((await client.CheckUsernameAvailabilityAsync(check)).Available);
        request.IdempotencyKey = Guid.NewGuid().ToString("D");
        await AssertRejected();
    }

    [Fact]
    public async Task RegisterVerificationOtp_Send_Cooldown_Verify_And_RejectReuse()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);

        var randomDigits = Random.Shared.Next(1000000, 9999999);
        var phone = $"+98912{randomDigits}";

        // 1. Request registration OTP via SMS
        var dispatch = await userClient.RequestOtpAsync(new RequestOtpGrpcRequest
        {
            Purpose = (int)OtpPurpose.RegisterVerification,
            Channel = (int)OtpChannel.Sms,
            Identifier = phone
        });

        Assert.True(dispatch.RetryAfterSeconds > 0);
        Assert.NotNull(dispatch.ExpiresAtUtc);
        Assert.NotNull(dispatch.ResendAvailableAtUtc);

        // 2. Immediate resend is blocked by cooldown
        var cooldownEx = await Assert.ThrowsAsync<RpcException>(() =>
            userClient.RequestOtpAsync(new RequestOtpGrpcRequest
            {
                Purpose = (int)OtpPurpose.RegisterVerification,
                Channel = (int)OtpChannel.Sms,
                Identifier = phone
            }).ResponseAsync);
        AssertRpcError(cooldownEx, StatusCode.FailedPrecondition, AuthErrors.OtpCooldownActive.Code);

        // 3. Retrieve real generated code from DeterministicOtpStore and verify
        var otpStore = Factory.Services.GetRequiredService<DeterministicOtpStore>();
        Assert.True(otpStore.TryGetLatest(OtpChannel.Sms, OtpPurpose.RegisterVerification, phone, out var code));
        Assert.False(string.IsNullOrWhiteSpace(code));

        var verifyRes = await userClient.VerifyRegisterOtpAsync(new VerifyRegisterOtpGrpcRequest
        {
            Channel = (int)OtpChannel.Sms,
            Identifier = phone,
            Code = code!
        });

        Assert.False(string.IsNullOrWhiteSpace(verifyRes.VerificationToken));
        Assert.NotNull(verifyRes.ExpiresAtUtc);

        // 4. Reusing the same OTP must fail (one-time use)
        var reuseEx = await Assert.ThrowsAsync<RpcException>(() =>
            userClient.VerifyRegisterOtpAsync(new VerifyRegisterOtpGrpcRequest
            {
                Channel = (int)OtpChannel.Sms,
                Identifier = phone,
                Code = code!
            }).ResponseAsync);
        AssertRpcError(reuseEx, StatusCode.Unauthenticated, AuthErrors.OtpInvalidOrExpired.Code);

        // 5. RegisterVerification for an already-taken email must fail
        var (existingUserId, _) = await RegisterAndLoginTestUserAsync(userClient, "otp_taken_email");
        string existingEmail;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            existingEmail = (await db.UserAccounts.SingleAsync(u => u.Id == existingUserId)).Email!.Value;
        }

        var takenEx = await Assert.ThrowsAsync<RpcException>(() =>
            userClient.RequestOtpAsync(new RequestOtpGrpcRequest
            {
                Purpose = (int)OtpPurpose.RegisterVerification,
                Channel = (int)OtpChannel.Email,
                Identifier = existingEmail
            }).ResponseAsync);
        AssertRpcError(takenEx, StatusCode.FailedPrecondition, UserErrors.EmailAlreadyTaken.Code);
    }

    [Fact]
    public async Task LoginWithOtp_Should_SucceedWithRealCode_And_InvalidateAfterMaxFailedAttempts()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var otpStore = Factory.Services.GetRequiredService<DeterministicOtpStore>();

        // 1. Successful OTP Login
        var (userId, _) = await RegisterAndLoginTestUserAsync(userClient, "otp_login_ok");
        string email;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            email = (await db.UserAccounts.SingleAsync(u => u.Id == userId)).Email!.Value;
        }

        await userClient.RequestOtpAsync(new RequestOtpGrpcRequest
        {
            Purpose = (int)OtpPurpose.Login,
            Channel = (int)OtpChannel.Email,
            Identifier = email
        });

        Assert.True(otpStore.TryGetLatest(OtpChannel.Email, OtpPurpose.Login, email, out var loginCode));

        var tokens = await userClient.LoginWithOtpAsync(new LoginWithOtpGrpcRequest
        {
            Channel = (int)OtpChannel.Email,
            Identifier = email,
            Code = loginCode!,
            DeviceId = $"dev-otp-login-{Guid.NewGuid():N}"[..28],
            DeviceType = (int)DeviceType.Android
        });

        Assert.Equal(userId.ToString("D"), tokens.UserId);
        Assert.False(string.IsNullOrWhiteSpace(tokens.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(tokens.RefreshToken));

        // 2. Brute-force protection: 5 wrong attempts invalidate the OTP immediately
        var (userId2, _) = await RegisterAndLoginTestUserAsync(userClient, "otp_brute");
        string email2;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            email2 = (await db.UserAccounts.SingleAsync(u => u.Id == userId2)).Email!.Value;
        }

        await userClient.RequestOtpAsync(new RequestOtpGrpcRequest
        {
            Purpose = (int)OtpPurpose.Login,
            Channel = (int)OtpChannel.Email,
            Identifier = email2
        });

        Assert.True(otpStore.TryGetLatest(OtpChannel.Email, OtpPurpose.Login, email2, out var realCode2));
        var wrongCode = realCode2 == "000000" ? "999999" : "000000";

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            var wrongEx = await Assert.ThrowsAsync<RpcException>(() =>
                userClient.LoginWithOtpAsync(new LoginWithOtpGrpcRequest
                {
                    Channel = (int)OtpChannel.Email,
                    Identifier = email2,
                    Code = wrongCode,
                    DeviceId = "dev-otp-brute",
                    DeviceType = (int)DeviceType.Android
                }).ResponseAsync);
            AssertRpcError(wrongEx, StatusCode.Unauthenticated, AuthErrors.OtpInvalidOrExpired.Code);
        }

        var maxEx = await Assert.ThrowsAsync<RpcException>(() =>
            userClient.LoginWithOtpAsync(new LoginWithOtpGrpcRequest
            {
                Channel = (int)OtpChannel.Email,
                Identifier = email2,
                Code = wrongCode,
                DeviceId = "dev-otp-brute",
                DeviceType = (int)DeviceType.Android
            }).ResponseAsync);
        AssertRpcError(maxEx, StatusCode.Unauthenticated, AuthErrors.OtpMaxAttemptsExceeded.Code);

        // Even the real code is now invalidated
        var afterMaxEx = await Assert.ThrowsAsync<RpcException>(() =>
            userClient.LoginWithOtpAsync(new LoginWithOtpGrpcRequest
            {
                Channel = (int)OtpChannel.Email,
                Identifier = email2,
                Code = realCode2!,
                DeviceId = "dev-otp-brute",
                DeviceType = (int)DeviceType.Android
            }).ResponseAsync);
        AssertRpcError(afterMaxEx, StatusCode.Unauthenticated, AuthErrors.OtpInvalidOrExpired.Code);
    }

    [Fact]
    public async Task ResetPasswordWithOtp_Should_ChangePassword_RevokeAllSessions_And_PreventEnumeration()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var otpStore = Factory.Services.GetRequiredService<DeterministicOtpStore>();

        // 1. Anti-Enumeration: non-existent email returns neutral success without actually sending OTP
        var ghostEmail = $"ghost_{Guid.NewGuid():N}@ekip.app";
        var neutralRes = await userClient.RequestOtpAsync(new RequestOtpGrpcRequest
        {
            Purpose = (int)OtpPurpose.ResetPassword,
            Channel = (int)OtpChannel.Email,
            Identifier = ghostEmail
        });
        Assert.True(neutralRes.RetryAfterSeconds > 0);
        Assert.False(otpStore.TryGetLatest(OtpChannel.Email, OtpPurpose.ResetPassword, ghostEmail, out _));

        // 2. Real user password reset
        var (userId, _) = await RegisterAndLoginTestUserAsync(userClient, "otp_reset_pw");
        string email;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            email = (await db.UserAccounts.SingleAsync(u => u.Id == userId)).Email!.Value;
        }

        await userClient.RequestOtpAsync(new RequestOtpGrpcRequest
        {
            Purpose = (int)OtpPurpose.ResetPassword,
            Channel = (int)OtpChannel.Email,
            Identifier = email
        });

        Assert.True(otpStore.TryGetLatest(OtpChannel.Email, OtpPurpose.ResetPassword, email, out var resetCode));

        const string newPassword = "BrandNewStrongPassword456!";
        var resetRes = await userClient.ResetPasswordWithOtpAsync(new ResetPasswordWithOtpGrpcRequest
        {
            Channel = (int)OtpChannel.Email,
            Identifier = email,
            Code = resetCode!,
            NewPassword = newPassword
        });
        Assert.True(resetRes.Success);

        // 3. All previous active sessions must be revoked with PasswordChanged reason
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var sessions = await db.UserDeviceSessions
                .AsNoTracking()
                .Where(s => s.UserId == userId)
                .ToListAsync();

            Assert.NotEmpty(sessions);
            Assert.All(sessions, s =>
            {
                Assert.True(s.IsRevoked);
                Assert.Equal(SessionRevokeReason.PasswordChanged, s.RevokedReason);
            });
        }

        // 4. Old password fails, new password succeeds
        var oldPassEx = await Assert.ThrowsAsync<RpcException>(() =>
            userClient.LoginAsync(new LoginGrpcRequest
            {
                IdentifierType = (int)LoginIdentifierType.Email,
                Identifier = email,
                Password = "StrongPassword123!",
                DeviceId = "dev-reset-check",
                DeviceType = (int)DeviceType.Android
            }).ResponseAsync);
        AssertRpcError(oldPassEx, StatusCode.Unauthenticated, AuthErrors.InvalidCredentials.Code);

        var newLogin = await userClient.LoginAsync(new LoginGrpcRequest
        {
            IdentifierType = (int)LoginIdentifierType.Email,
            Identifier = email,
            Password = newPassword,
            DeviceId = "dev-reset-check",
            DeviceType = (int)DeviceType.Android
        });
        Assert.Equal(userId.ToString("D"), newLogin.UserId);
    }

    [Fact]
    public async Task TwoFactorOtp_Should_EnableAccountTwoFactor_And_GuardMissingTargetOrUnauth()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var otpStore = Factory.Services.GetRequiredService<DeterministicOtpStore>();

        var (userId, accessToken) = await RegisterAndLoginTestUserAsync(userClient, "otp_2fa");

        string email;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            email = (await db.UserAccounts.SingleAsync(u => u.Id == userId)).Email!.Value;
        }

        // 1. SMS 2FA fails because user has no phone number
        var missingPhoneEx = await Assert.ThrowsAsync<RpcException>(() =>
            userClient.RequestTwoFactorOtpAsync(
                new RequestTwoFactorOtpGrpcRequest { Channel = (int)OtpChannel.Sms },
                headers: AuthHeaders(accessToken)).ResponseAsync);
        AssertRpcError(missingPhoneEx, StatusCode.InvalidArgument, AuthErrors.TwoFactorTargetMissing.Code);

        // 2. Email 2FA succeeds and enables TwoFactorEnabled
        await userClient.RequestTwoFactorOtpAsync(
            new RequestTwoFactorOtpGrpcRequest { Channel = (int)OtpChannel.Email },
            headers: AuthHeaders(accessToken));

        Assert.True(otpStore.TryGetLatest(OtpChannel.Email, OtpPurpose.TwoFactor, email, out var twoFaCode));

        var enableRes = await userClient.SetTwoFactorWithOtpAsync(new SetTwoFactorWithOtpGrpcRequest
        {
            Code = twoFaCode!,
            Enable = true
        }, headers: AuthHeaders(accessToken));
        Assert.True(enableRes.Success);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var account = await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == userId);
            Assert.True(account.TwoFactorEnabled);
        }

        var settings = await userClient.GetSecuritySettingsAsync(
            new GetSecuritySettingsGrpcRequest(), headers: AuthHeaders(accessToken));
        Assert.True(settings.TwoFactorEnabled);
        Assert.True(settings.HasEmail);
        Assert.False(settings.HasPhone);

        var login = await userClient.LoginAsync(new LoginGrpcRequest
        {
            IdentifierType = (int)LoginIdentifierType.Email, Identifier = email,
            Password = "StrongPassword123!", DeviceId = "second-device", DeviceType = (int)DeviceType.Android
        });
        Assert.Empty(login.AccessToken);
        Assert.Empty(login.RefreshToken);
        Assert.Empty(login.SessionId);
        Assert.NotNull(login.TwoFactorChallenge);
        Assert.Equal((int)OtpChannel.Email, login.TwoFactorChallenge.Channel);
        Assert.True(otpStore.TryGetLatest(OtpChannel.Email, OtpPurpose.TwoFactor, email, out var loginCode));
        var completion = new CompleteTwoFactorLoginGrpcRequest
        {
            ChallengeToken = login.TwoFactorChallenge.ChallengeToken,
            DeviceId = "other-device", Code = loginCode!
        };
        async Task AssertInvalidChallenge()
        {
            var ex = await Assert.ThrowsAsync<RpcException>(() =>
                userClient.CompleteTwoFactorLoginAsync(completion).ResponseAsync);
            AssertRpcError(ex, StatusCode.Unauthenticated, AuthErrors.OtpInvalidOrExpired.Code);
        }
        await AssertInvalidChallenge();
        completion.DeviceId = "second-device";
        completion.Code = loginCode == "000000" ? "111111" : "000000";
        await AssertInvalidChallenge();
        completion.Code = loginCode!;
        var session = await userClient.CompleteTwoFactorLoginAsync(completion);
        Assert.Equal(userId.ToString("D"), session.UserId);
        Assert.NotEmpty(session.AccessToken);
        await AssertInvalidChallenge();

        await userClient.RequestOtpAsync(new RequestOtpGrpcRequest
        {
            Purpose = (int)OtpPurpose.Login, Channel = (int)OtpChannel.Email, Identifier = email
        });
        Assert.True(otpStore.TryGetLatest(OtpChannel.Email, OtpPurpose.Login, email, out var singleCode));
        var denied = await Assert.ThrowsAsync<RpcException>(() => userClient.LoginWithOtpAsync(new LoginWithOtpGrpcRequest
        {
            Channel = (int)OtpChannel.Email, Identifier = email, Code = singleCode!,
            DeviceId = "otp-device", DeviceType = (int)DeviceType.Android
        }).ResponseAsync);
        AssertRpcError(denied, StatusCode.PermissionDenied, AuthErrors.PrimaryLoginRequired.Code);

        // 3. Unauthenticated request rejected
        var unauthEx = await Assert.ThrowsAsync<RpcException>(() =>
            userClient.RequestTwoFactorOtpAsync(
                new RequestTwoFactorOtpGrpcRequest { Channel = (int)OtpChannel.Email }).ResponseAsync);
        Assert.Equal(StatusCode.Unauthenticated, unauthEx.StatusCode);
    }

    [Fact]
    public async Task OtpValidationGuards_Should_RejectInvalidPurposeCodeAndWeakPassword()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);

        // TwoFactor cannot be requested via public RequestOtp endpoint
        var badPurposeEx = await Assert.ThrowsAsync<RpcException>(() =>
            userClient.RequestOtpAsync(new RequestOtpGrpcRequest
            {
                Purpose = (int)OtpPurpose.TwoFactor,
                Channel = (int)OtpChannel.Email,
                Identifier = "test@ekip.app"
            }).ResponseAsync);
        AssertRpcError(badPurposeEx, StatusCode.InvalidArgument, AuthErrors.InvalidOtpPurpose.Code);

        // Non-numeric code rejected
        var badCodeEx = await Assert.ThrowsAsync<RpcException>(() =>
            userClient.VerifyRegisterOtpAsync(new VerifyRegisterOtpGrpcRequest
            {
                Channel = (int)OtpChannel.Email,
                Identifier = "test@ekip.app",
                Code = "12ab56"
            }).ResponseAsync);
        AssertRpcError(badCodeEx, StatusCode.InvalidArgument, AuthErrors.InvalidOtpCode.Code);

        // Weak password rejected
        var weakPwEx = await Assert.ThrowsAsync<RpcException>(() =>
            userClient.ResetPasswordWithOtpAsync(new ResetPasswordWithOtpGrpcRequest
            {
                Channel = (int)OtpChannel.Email,
                Identifier = "test@ekip.app",
                Code = "123456",
                NewPassword = "123"
            }).ResponseAsync);
        AssertRpcError(weakPwEx, StatusCode.InvalidArgument, UserErrors.InvalidPassword.Code);
    }
}