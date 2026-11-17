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
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ekip.IntegrationTests;

[Collection("IntegrationTests")]
public sealed class Phase1VerticalSliceTests(IntegrationTestWebAppFactory factory)
    : IClassFixture<IntegrationTestWebAppFactory>
{
    [Fact]
    public async Task FullPhase1Flow_GrpcRegister_ReferralOutbox_ForUpdate_And_DapperRead_ShouldSucceed()
    {
        using var channel = GrpcChannel.ForAddress(
            "http://localhost",
            new GrpcChannelOptions { HttpClient = factory.CreateDefaultClient() });

        var userClient = new UserGrpc.UserGrpcClient(channel);
        var gamificationClient = new GamificationGrpc.GamificationGrpcClient(channel);

        // 1. Register Inviter (User A) via gRPC + Verify Redis Idempotency Replay
        var inviterIdempotencyKey = Guid.CreateVersion7().ToString("D");
        var registerInviterRequest = new RegisterUserGrpcRequest
        {
            IdempotencyKey = inviterIdempotencyKey,
            Username = "inviter_hero",
            Password = "StrongPassword123!",
            FirstName = "Ali",
            LastName = "Rezaei",
            UserGender = (int)Gender.Male,
            BirthDate = "1998-05-15",
            Email = "inviter@ekip.app"
        };

        var inviterResponse1 = await userClient.RegisterUserAsync(registerInviterRequest);
        var inviterResponse2 = await userClient.RegisterUserAsync(registerInviterRequest);

        Assert.Equal(inviterResponse1.UserId, inviterResponse2.UserId);
        var inviterId = Guid.Parse(inviterResponse1.UserId);

        // Fetch Inviter's generated ReferralCode from DB
        string inviterReferralCode;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            inviterReferralCode = await db.Set<UserAccount>()
                .Where(u => u.Id == inviterId)
                .Select(u => u.ReferralCode)
                .SingleAsync();
        }

        // 2. Register Referred User (User B) using Inviter's ReferralCode via gRPC
        var registerReferredRequest = new RegisterUserGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Username = "referred_friend",
            Password = "StrongPassword123!",
            FirstName = "Sara",
            LastName = "Ahmadi",
            UserGender = (int)Gender.Female,
            BirthDate = "2000-10-20",
            Email = "referred@ekip.app",
            ReferralCode = inviterReferralCode
        };

        var referredResponse = await userClient.RegisterUserAsync(registerReferredRequest);
        var referredUserId = Guid.Parse(referredResponse.UserId);

        // 3. Wait for MassTransit Outbox -> RabbitMQ -> UserRegisteredConsumer (FOR UPDATE + Ledger)
        var bonusApplied = await WaitUntilAsync(async () =>
        {
            var history = await gamificationClient.GetReputationHistoryAsync(new GetReputationHistoryGrpcRequest
            {
                UserId = inviterId.ToString("D"),
                PageSize = 10
            });

            return history.Items.Count == 1;
        }, TimeSpan.FromSeconds(15));

        Assert.True(bonusApplied, "Timed out waiting for UserRegisteredConsumer to process ReferralBonus.");

        // 4. Verify JSONB (MoodWidget, SocialLinks, PlanEntitlements) & varchar[] (Interests) Materialization
        var nowUtc = DateTime.UtcNow;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var profile = await db.Set<UserProfile>().SingleAsync(p => p.UserId == inviterId);
            profile.SetMoodWidget(MoodWidget.Create("🔥", "Building Ekip", "#FF5733", nowUtc).Value);
            profile.ReplaceSocialLinks([SocialLink.Create("github", "https://github.com/ekip", nowUtc).Value]);
            profile.ReplaceInterests(["coding", "boardgames"], nowUtc);

            var plan = SubscriptionPlan.Create(
                code: "PRO_TEST",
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

        // Verify EF Core HasJsonbConversion round-trip in a fresh scope
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var loadedPlan = await db.Set<SubscriptionPlan>()
                .AsNoTracking()
                .SingleAsync(p => p.Code == "PRO_TEST");

            Assert.Equal(5, loadedPlan.Entitlements.MaxActiveEkips);
            Assert.Equal("gold", loadedPlan.Entitlements.CustomPerks!["badge"]);
        }

        // 5. Verify Dapper Read + Redis Cache-Aside via gRPC GetUserProfile
        var profileResponse = await userClient.GetUserProfileAsync(new GetUserProfileGrpcRequest
        {
            UserId = inviterId.ToString("D")
        });

        Assert.Equal("inviter_hero", profileResponse.Username);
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
            UserId = inviterId.ToString("D"),
            PageSize = 10
        });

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
        using var channel = GrpcChannel.ForAddress(
            "http://localhost",
            new GrpcChannelOptions { HttpClient = factory.CreateDefaultClient() });

        var userClient = new UserGrpc.UserGrpcClient(channel);
        var gamificationClient = new GamificationGrpc.GamificationGrpcClient(channel);

        var influencerResponse = await userClient.RegisterUserAsync(new RegisterUserGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Username = "influencer_star",
            Password = "StrongPassword123!",
            FirstName = "Reza",
            LastName = "Golzar",
            UserGender = (int)Gender.Male,
            BirthDate = "1995-01-01",
            Email = "influencer@ekip.app"
        });

        var influencerId = Guid.Parse(influencerResponse.UserId);

        string influencerReferralCode;
        using (var scope = factory.Services.CreateScope())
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
            var request = new RegisterUserGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                Username = $"fan_user_{index}_{Guid.NewGuid():N}"[..20],
                Password = "StrongPassword123!",
                FirstName = $"Fan{index}",
                LastName = "Tester",
                UserGender = (int)Gender.Female,
                BirthDate = "1999-01-01",
                Email = $"fan_{index}_{Guid.NewGuid():N}"[..25] + "@ekip.app",
                ReferralCode = influencerReferralCode
            };

            return await userClient.RegisterUserAsync(request);
        });

        var registeredFans = await Task.WhenAll(registrationTasks);
        Assert.Equal(concurrentCount, registeredFans.Length);

        var allProcessed = await WaitUntilAsync(async () =>
        {
            var history = await gamificationClient.GetReputationHistoryAsync(new GetReputationHistoryGrpcRequest
            {
                UserId = influencerId.ToString("D"),
                PageSize = 20
            });

            return history.Items.Count == concurrentCount;
        }, TimeSpan.FromSeconds(25));

        Assert.True(allProcessed, $"Timed out waiting for all {concurrentCount} concurrent referral bonuses to be processed.");

        var influencerProfile = await userClient.GetUserProfileAsync(new GetUserProfileGrpcRequest
        {
            UserId = influencerId.ToString("D")
        });

        Assert.Equal(150, influencerProfile.TotalXp);
        Assert.Equal(2, influencerProfile.CurrentLevel);
        Assert.Equal(300, influencerProfile.NextLevelXp);

        using (var scope = factory.Services.CreateScope())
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
    [Fact]
    public async Task UserProfile_TaskBasedUpdates_And_AIEventDrift_ShouldSucceed()
    {
        using var channel = GrpcChannel.ForAddress(
            "http://localhost",
            new GrpcChannelOptions { HttpClient = factory.CreateDefaultClient() });

        var userClient = new UserGrpc.UserGrpcClient(channel);

        var regResponse = await userClient.RegisterUserAsync(new RegisterUserGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Username = "drift_user_" + Guid.NewGuid().ToString("N")[..8],
            Password = "StrongPassword123!",
            FirstName = "Sohrab",
            LastName = "Sepehri",
            UserGender = (int)Gender.Male,
            BirthDate = "1990-10-07",
            Email = "sohrab_" + Guid.NewGuid().ToString("N")[..8] + "@ekip.app"
        });
        var userId = regResponse.UserId;
        var userGuid = Guid.Parse(userId);

        await userClient.SetMoodWidgetAsync(new SetMoodWidgetGrpcRequest
        {
            UserId = userId,
            MoodEmoji = "🎨",
            MoodDescription = "Poetry and Art",
            MoodColor = "#336699"
        });

        var profileWithMood = await userClient.GetUserProfileAsync(new GetUserProfileGrpcRequest { UserId = userId });
        Assert.Equal("🎨", profileWithMood.MoodWidget?.MoodEmoji);

        await userClient.SetMoodWidgetAsync(new SetMoodWidgetGrpcRequest { UserId = userId, ClearMood = true });
        var profileNoMood = await userClient.GetUserProfileAsync(new GetUserProfileGrpcRequest { UserId = userId });
        Assert.Null(profileNoMood.MoodWidget);

        await userClient.UpdateUserInterestsAsync(new UpdateUserInterestsGrpcRequest
        {
            UserId = userId,
            Interests = { "Poetry", "poetry", " POETRY ", "Nature" }
        });

        var profileInterests = await userClient.GetUserProfileAsync(new GetUserProfileGrpcRequest { UserId = userId });
        Assert.Equal(2, profileInterests.Interests.Count);
        Assert.Equal(["Poetry", "Nature"], profileInterests.Interests);

        int initialOutboxCount;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            initialOutboxCount = await db.Set<Ekip.Domain.Entities.User.UserProfile>().CountAsync();
        }

        await userClient.UpdateProfileDetailsAsync(new UpdateProfileDetailsGrpcRequest
        {
            UserId = userId,
            FirstName = "Sohrab-Ali",
            LastName = "Sepehri-Nia"
        });

        var profileNameUpdated = await userClient.GetUserProfileAsync(new GetUserProfileGrpcRequest { UserId = userId });
        Assert.Equal("Sohrab-Ali", profileNameUpdated.FirstName);

        await userClient.UpdateProfileDetailsAsync(new UpdateProfileDetailsGrpcRequest
        {
            UserId = userId,
            FirstName = "Sohrab-Ali",
            LastName = "Sepehri-Nia",
            Bio = "Water, foot of the poplar, clean air.",
            JobTitle = "Poet & Painter",
            MbtiTypes = (int)PersonalMbtiTypes.INFP
        });

        var finalProfile = await userClient.GetUserProfileAsync(new GetUserProfileGrpcRequest { UserId = userId });
        Assert.Equal("Water, foot of the poplar, clean air.", finalProfile.Bio);
        Assert.Equal((int)PersonalMbtiTypes.INFP, finalProfile.MbtiTypes);
    }

    [Fact]
    public async Task UserProfile_BoundaryViolationsAndInvalidInputs_ShouldStrictlyFail()
    {
        using var channel = GrpcChannel.ForAddress(
            "http://localhost",
            new GrpcChannelOptions { HttpClient = factory.CreateDefaultClient() });

        var userClient = new UserGrpc.UserGrpcClient(channel);

        var regResponse = await userClient.RegisterUserAsync(new RegisterUserGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Username = "boundary_user_" + Guid.NewGuid().ToString("N")[..8],
            Password = "StrongPassword123!",
            FirstName = "Nima",
            LastName = "Yushij",
            UserGender = (int)Gender.Male,
            BirthDate = "1988-11-12",
            Email = "nima_" + Guid.NewGuid().ToString("N")[..8] + "@ekip.app"
        });
        var validUserId = regResponse.UserId;

        var nonExistentUserId = Guid.CreateVersion7().ToString("D");
        var notFoundEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.SetMoodWidgetAsync(new SetMoodWidgetGrpcRequest
            {
                UserId = nonExistentUserId,
                MoodEmoji = "🔥"
            });
        });
        Assert.Equal(StatusCode.NotFound, notFoundEx.StatusCode);
        Assert.Equal("USER.PROFILE_NOT_FOUND", notFoundEx.Trailers.GetValue("x-error-code"));

        var tooManyTags = Enumerable.Range(1, 21).Select(i => $"Tag_{i}").ToList();
        var tooManyInterestsEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            var req = new UpdateUserInterestsGrpcRequest { UserId = validUserId };
            req.Interests.AddRange(tooManyTags);
            await userClient.UpdateUserInterestsAsync(req);
        });
        Assert.Equal(StatusCode.InvalidArgument, tooManyInterestsEx.StatusCode);
        var interestsErrorCode = tooManyInterestsEx.Trailers.GetValue("x-error-code");
        var interestsErrorsJson = tooManyInterestsEx.Trailers.GetValue("x-errors-json");
        Assert.True(interestsErrorCode == "USER.TOO_MANY_INTERESTS" || (interestsErrorsJson != null && interestsErrorsJson.Contains("USER.TOO_MANY_INTERESTS")));

        var invalidTagEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            var req = new UpdateUserInterestsGrpcRequest { UserId = validUserId };
            req.Interests.AddRange(["ValidTag", "   ", ""]);
            await userClient.UpdateUserInterestsAsync(req);
        });
        Assert.Equal(StatusCode.InvalidArgument, invalidTagEx.StatusCode);
        var tagErrorCode = invalidTagEx.Trailers.GetValue("x-error-code");
        var tagErrorsJson = invalidTagEx.Trailers.GetValue("x-errors-json");
        Assert.True(tagErrorCode == "USER.INVALID_INTEREST" || (tagErrorsJson != null && tagErrorsJson.Contains("USER.INVALID_INTEREST")));

        var tooManyLinksEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            var req = new UpdateUserSocialLinksGrpcRequest { UserId = validUserId };
            for (var i = 1; i <= 11; i++)
            {
                req.SocialLinks.Add(new SocialLinkGrpcDto { Platform = $"platform_{i}", Url = $"https://link_{i}.com" });
            }
            await userClient.UpdateUserSocialLinksAsync(req);
        });
        Assert.Equal(StatusCode.InvalidArgument, tooManyLinksEx.StatusCode);
        var linkErrorCode = tooManyLinksEx.Trailers.GetValue("x-error-code");
        var linkErrorsJson = tooManyLinksEx.Trailers.GetValue("x-errors-json");
        Assert.True(linkErrorCode == "USER.TOO_MANY_SOCIAL_LINKS" || (linkErrorsJson != null && linkErrorsJson.Contains("USER.TOO_MANY_SOCIAL_LINKS")));

        var invalidNameEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.UpdateProfileDetailsAsync(new UpdateProfileDetailsGrpcRequest
            {
                UserId = validUserId,
                FirstName = "   ",
                LastName = "ValidLastName"
            });
        });
        Assert.Equal(StatusCode.InvalidArgument, invalidNameEx.StatusCode);
        var nameErrorCode = invalidNameEx.Trailers.GetValue("x-error-code");
        var nameErrorsJson = invalidNameEx.Trailers.GetValue("x-errors-json");
        Assert.True(nameErrorCode == "USER.INVALID_FIRST_NAME" || (nameErrorsJson != null && nameErrorsJson.Contains("USER.INVALID_FIRST_NAME")));
    }


    private static async Task<bool> WaitUntilAsync(Func<Task<bool>> condition, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (await condition())
                return true;

            await Task.Delay(250);
        }

        return false;
    }
}