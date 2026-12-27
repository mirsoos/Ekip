using Ekip.Api.Grpc.Gamification;
using Ekip.Api.Grpc.User;
using Ekip.Application.Caching;
using Ekip.Application.Interfaces;
using Ekip.Domain.Entities.Gamification;
using Ekip.Domain.Entities.Subscription;
using Ekip.Domain.Entities.User;
using Ekip.Domain.Enums.Gamification;
using Ekip.Domain.Enums.User;
using Ekip.Domain.ValueObjects.Subscription;
using Ekip.Domain.ValueObjects.User;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ekip.IntegrationTests.Features.User;

[Collection("IntegrationTests")]
public sealed class UserRegistrationTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task FullRegistrationFlow_ReferralOutbox_ForUpdate_And_DapperRead_ShouldSucceed()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var gamificationClient = new GamificationGrpc.GamificationGrpcClient(channel);

        await EnsureFreeTierSubscriptionPlanExistsAsync();

        // 1. Register Inviter via gRPC + Verify Redis Idempotency Replay
        var inviterIdempotencyKey = Guid.CreateVersion7().ToString("D");
        var registerInviterRequest = new RegisterUserGrpcRequest
        {
            IdempotencyKey = inviterIdempotencyKey,
            Username = "inviter_hero_" + Guid.NewGuid().ToString("N")[..6],
            Password = "StrongPassword123!",
            FirstName = "Ali",
            LastName = "Rezaei",
            UserGender = (int)Gender.Male,
            BirthDate = "1998-05-15",
            Email = $"inviter_{Guid.NewGuid():N}"[..20] + "@ekip.app"
        };

        registerInviterRequest.EmailVerificationToken =
            await VerifyContactAsync(userClient, OtpChannel.Email, registerInviterRequest.Email);
        var inviterResponse1 = await userClient.RegisterUserAsync(registerInviterRequest);
        var inviterResponse2 = await userClient.RegisterUserAsync(registerInviterRequest);

        Assert.Equal(inviterResponse1.UserId, inviterResponse2.UserId);
        var inviterId = Guid.Parse(inviterResponse1.UserId);

        var inviterLogin = await userClient.LoginAsync(new LoginGrpcRequest
        {
            IdentifierType = (int)LoginIdentifierType.Username,
            Identifier = registerInviterRequest.Username,
            Password = "StrongPassword123!",
            DeviceId = "inviter-reg-dev",
            DeviceType = (int)DeviceType.Android
        });

        string inviterReferralCode;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            inviterReferralCode = await db.Set<UserAccount>()
                .Where(u => u.Id == inviterId)
                .Select(u => u.ReferralCode)
                .SingleAsync();
        }

        // 2. Register Referred User using Inviter's ReferralCode
        var registerReferredRequest = new RegisterUserGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Username = "referred_friend_" + Guid.NewGuid().ToString("N")[..6],
            Password = "StrongPassword123!",
            FirstName = "Sara",
            LastName = "Ahmadi",
            UserGender = (int)Gender.Female,
            BirthDate = "2000-10-20",
            Email = $"referred_{Guid.NewGuid():N}"[..20] + "@ekip.app",
            ReferralCode = inviterReferralCode
        };

        registerReferredRequest.EmailVerificationToken =
            await VerifyContactAsync(userClient, OtpChannel.Email, registerReferredRequest.Email);
        var referredResponse = await userClient.RegisterUserAsync(registerReferredRequest);
        var referredUserId = Guid.Parse(referredResponse.UserId);

        // 3. Wait for MassTransit Outbox -> RabbitMQ -> UserRegisteredConsumer
        var bonusApplied = await WaitUntilAsync(async () =>
        {
            var history = await gamificationClient.GetReputationHistoryAsync(new GetReputationHistoryGrpcRequest
            {
                PageSize = 10
            }, headers: AuthHeaders(inviterLogin.AccessToken));

            return history.Items.Count == 1;
        }, TimeSpan.FromSeconds(15));

        Assert.True(bonusApplied, "Timed out waiting for UserRegisteredConsumer to process ReferralBonus.");

        // 4. Verify JSONB & varchar[] Materialization + SubscriptionPlan round-trip
        var nowUtc = DateTime.UtcNow;
        var planCode = $"PRO_TEST_{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var profile = await db.Set<UserProfile>().SingleAsync(p => p.UserId == inviterId);
            profile.SetMoodWidget(MoodWidget.Create("🔥", "Building Ekip", "#FF5733", nowUtc).Value);
            profile.ReplaceSocialLinks([SocialLink.Create("github", "https://github.com/ekip", nowUtc).Value]);
            profile.ReplaceInterests(["coding", "boardgames"], nowUtc);

            var plan = SubscriptionPlan.Create(
                code: planCode,
                title: "Pro Plan",
                price: SubscriptionPrice.Create(99000m, "IRR").Value,
                entitlements: PlanEntitlements.Create(
                    maxActiveEkips: 5,
                    dailyAiMessagesQuota: 50,
                    canCreateRecurringEkips: true,
                    canCreateBusinessEkips: false,
                    customPerks: new Dictionary<string, string> { ["badge"] = "gold" }).Value,
                durationDays: 30).Value;

            db.Set<SubscriptionPlan>().Add(plan);
            await uow.SaveChangesAsync();

            var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
            await cache.RemoveAsync(RedisSchemaKey.UserProfile(inviterId));
        }

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var loadedPlan = await db.Set<SubscriptionPlan>()
                .AsNoTracking()
                .SingleAsync(p => p.Code == planCode);

            Assert.Equal(5, loadedPlan.Entitlements.MaxActiveEkips);
            Assert.Equal("gold", loadedPlan.Entitlements.CustomPerks!["badge"]);
        }

        // 5. Verify Dapper Read + Redis Cache-Aside via authenticated gRPC GetUserProfile
        var profileResponse = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = inviterId.ToString("D") },
            headers: AuthHeaders(inviterLogin.AccessToken));

        Assert.Equal(registerInviterRequest.Username, profileResponse.Username);
        Assert.Equal(30, profileResponse.TotalXp);
        Assert.Equal(1, profileResponse.CurrentLevel);
        Assert.Equal(100, profileResponse.NextLevelXp);
        Assert.NotNull(profileResponse.MoodWidget);
        Assert.Equal("🔥", profileResponse.MoodWidget.MoodEmoji);
        Assert.Single(profileResponse.SocialLinks);
        Assert.Equal("github", profileResponse.SocialLinks[0].Platform);
        Assert.Equal(["coding", "boardgames"], profileResponse.Interests);

        // 6. Verify Dapper Keyset Pagination via gRPC GetReputationHistory
        var historyResponse = await gamificationClient.GetReputationHistoryAsync(new GetReputationHistoryGrpcRequest
        {
            PageSize = 10
        }, headers: AuthHeaders(inviterLogin.AccessToken));

        Assert.Single(historyResponse.Items);
        var ledgerItem = historyResponse.Items[0];
        Assert.Equal((int)ReputationEventType.ReferralBonus, ledgerItem.EventType);
        Assert.Equal(30, ledgerItem.XpDelta);
        Assert.Equal(30, ledgerItem.XpBalanceAfter);
        Assert.Equal(5, ledgerItem.HonorDelta);
        Assert.Equal(5, ledgerItem.HonorBalanceAfter);
        Assert.Equal(referredUserId.ToString("D"), ledgerItem.ReferenceEntityId);
    }

    [Fact]
    public async Task ConcurrentReferrals_ForSingleInfluencer_ShouldApplyAllBonusesWithoutLostUpdate()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var gamificationClient = new GamificationGrpc.GamificationGrpcClient(channel);

        var (influencerId, influencerToken) = await RegisterAndLoginTestUserAsync(userClient, "influencer");

        string influencerReferralCode;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            influencerReferralCode = await db.Set<UserAccount>()
                .Where(u => u.Id == influencerId)
                .Select(u => u.ReferralCode)
                .SingleAsync();
        }

        const int concurrentCount = 5;
        var registrationTasks = Enumerable.Range(1, concurrentCount).Select(async index =>
        {
            var email = $"fan_{index}_{Guid.NewGuid():N}"[..25] + "@ekip.app";
            return await userClient.RegisterUserAsync(new RegisterUserGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                Username = $"fan_user_{index}_{Guid.NewGuid():N}"[..20],
                Password = "StrongPassword123!",
                FirstName = $"Fan{index}",
                LastName = "Tester",
                UserGender = (int)Gender.Female,
                BirthDate = "1999-01-01",
                Email = email,
                EmailVerificationToken = await VerifyContactAsync(userClient, OtpChannel.Email, email),
                ReferralCode = influencerReferralCode
            });
        });

        var registeredFans = await Task.WhenAll(registrationTasks);
        Assert.Equal(concurrentCount, registeredFans.Length);

        var allProcessed = await WaitUntilAsync(async () =>
        {
            var history = await gamificationClient.GetReputationHistoryAsync(new GetReputationHistoryGrpcRequest
            {
                PageSize = 20
            }, headers: AuthHeaders(influencerToken));

            return history.Items.Count == concurrentCount;
        }, TimeSpan.FromSeconds(25));

        Assert.True(allProcessed, $"Timed out waiting for all {concurrentCount} concurrent referral bonuses to be processed.");

        var influencerProfile = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = influencerId.ToString("D") },
            headers: AuthHeaders(influencerToken));

        Assert.Equal(150, influencerProfile.TotalXp);
        Assert.Equal(2, influencerProfile.CurrentLevel);
        Assert.Equal(300, influencerProfile.NextLevelXp);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var ledgers = await db.Set<ReputationLedger>()
                .Where(l => l.UserId == influencerId && l.EventType == ReputationEventType.ReferralBonus)
                .OrderBy(l => l.CreatedAtUtc)
                .ToListAsync();

            Assert.Equal(concurrentCount, ledgers.Count);
            Assert.Equal(150, ledgers[^1].XpBalanceAfter);
            Assert.Equal(25, ledgers[^1].HonorBalanceAfter);

            var fanIds = registeredFans.Select(f => Guid.Parse(f.UserId)).ToHashSet();
            var ledgerReferenceIds = ledgers.Select(l => l.ReferenceEntityId!.Value).ToHashSet();
            Assert.Equal(fanIds, ledgerReferenceIds);
        }
    }
}