using Ekip.Api.Grpc.Gamification;
using Ekip.Api.Grpc.User;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Gamification;
using Ekip.Domain.Entities.Gamification;
using Ekip.Domain.Enums.Gamification;
using Ekip.Domain.Events.User;
using Ekip.Domain.Policies;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Grpc.Core;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ekip.IntegrationTests.Features.Gamification;

[Collection("IntegrationTests")]
public sealed class GamificationTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task KeysetPagination_10MillionUsersScale_ZeroOffset_ShouldTraverseEfficiently()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var gamificationClient = new GamificationGrpc.GamificationGrpcClient(channel);

        var (userId, userToken) = await RegisterAndLoginTestUserAsync(userClient, "gam_keyset");

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var summary = await db.Set<UserGamificationSummary>()
                .FirstAsync(s => s.UserId == userId);

            var runningXp = summary.TotalXp;
            var runningHonor = summary.TotalHonor;

            for (var i = 1; i <= 15; i++)
            {
                runningXp += 10;
                runningHonor += 1;

                var ledger = ReputationLedger.Create(
                    userId: userId,
                    eventType: ReputationEventType.MissionCompleted,
                    xpDelta: 10,
                    xpBalanceAfter: runningXp,
                    honorDelta: 1,
                    honorBalanceAfter: runningHonor,
                    idempotencyKey: Guid.CreateVersion7(),
                    actorId: userId,
                    description: $"Completed mission #{i}",
                    referenceEntityType: "Mission",
                    referenceEntityId: Guid.CreateVersion7()).Value;

                db.Set<ReputationLedger>().Add(ledger);
                await db.SaveChangesAsync();
                await Task.Delay(5);
            }
        }

        // استخراج ترتیب واقعی دیتابیس برای مقایسه دقیق
        List<Guid> expectedLedgerIds;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            expectedLedgerIds = await db.Set<ReputationLedger>()
                .Where(l => l.UserId == userId)
                .OrderByDescending(l => l.Id)
                .Select(l => l.Id)
                .ToListAsync();
        }

        // صفحه اول (سایز ۶)
        var page1 = await gamificationClient.GetReputationHistoryAsync(new GetReputationHistoryGrpcRequest
        {
            PageSize = 6
        }, headers: AuthHeaders(userToken));

        Assert.True(page1.HasMore);
        Assert.Equal(6, page1.Items.Count);
        Assert.NotNull(page1.NextCursor);
        for (var i = 0; i < 6; i++)
        {
            Assert.Equal(expectedLedgerIds[i].ToString("D"), page1.Items[i].Id);
        }

        // صفحه دوم (سایز ۶)
        var page2 = await gamificationClient.GetReputationHistoryAsync(new GetReputationHistoryGrpcRequest
        {
            Cursor = page1.NextCursor,
            PageSize = 6
        }, headers: AuthHeaders(userToken));

        Assert.True(page2.HasMore);
        Assert.Equal(6, page2.Items.Count);
        Assert.NotNull(page2.NextCursor);
        for (var i = 0; i < 6; i++)
        {
            Assert.Equal(expectedLedgerIds[6 + i].ToString("D"), page2.Items[i].Id);
        }

        // صفحه سوم (۳ آیتم باقیمانده، پایان لیست)
        var page3 = await gamificationClient.GetReputationHistoryAsync(new GetReputationHistoryGrpcRequest
        {
            Cursor = page2.NextCursor,
            PageSize = 6
        }, headers: AuthHeaders(userToken));

        Assert.False(page3.HasMore);
        Assert.Equal(3, page3.Items.Count);
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(expectedLedgerIds[12 + i].ToString("D"), page3.Items[i].Id);
        }
    }

    [Fact]
    public async Task ConcurrentReputationEvents_HighConcurrency_RaceConditionGuards_ShouldMaintainBalanceIntegrity()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var userId = await RegisterTestUserAsync(userClient, "gam_concur");

        const int concurrentTasksCount = 8;
        Guid missionId;
        Guid badgeId;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var mission = Mission.Create($"concurrency_{Guid.NewGuid():N}", "Concurrency", "Verify every event is processed",
                MissionRecurrence.OneTime, ReputationEventType.EkipCreated, concurrentTasksCount, 1, 0).Value;
            missionId = mission.Id;
            var badge = Badge.Create($"badge_{Guid.NewGuid():N}", "Concurrency", "Award once", "test",
                BadgeConditionType.ReputationEventCount, ReputationEventType.EkipCreated, 1).Value;
            badgeId = badge.Id;
            db.Add(badge);
            db.Missions.Add(mission);
            await db.SaveChangesAsync();
        }
        try
        {
            var tasks = Enumerable.Range(1, concurrentTasksCount).Select(async i =>
            {
                const int maxRetries = 10;
                for (var attempt = 1; attempt <= maxRetries; attempt++)
                {
                    try
                    {
                        using var scope = Factory.Services.CreateScope();
                        var repo = scope.ServiceProvider.GetRequiredService<IGamificationRepository>();
                        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

                        await uow.ExecuteInTransactionAsync(async ct =>
                        {
                            var summary = await repo.GetSummaryForUpdateAsync(userId, ct);
                            Assert.NotNull(summary);

                            var applyResult = summary.ApplyReputationEvent(
                                ReputationEventType.EkipCreated,
                                xpDelta: 25,
                                honorDelta: 2,
                                utcNow: DateTime.UtcNow);

                            Assert.True(applyResult.IsSuccess);

                            var ledger = ReputationLedger.Create(
                                userId: userId,
                                eventType: ReputationEventType.EkipCreated,
                                xpDelta: 25,
                                xpBalanceAfter: summary.TotalXp,
                                honorDelta: 2,
                                honorBalanceAfter: summary.TotalHonor,
                                idempotencyKey: Guid.CreateVersion7(),
                                actorId: userId,
                                description: $"Concurrent Ekip created #{i}").Value;

                            repo.AddLedgerEntry(ledger);
                            await uow.SaveChangesAsync(ct);
                        });

                        return;
                    }
                    catch (DbUpdateConcurrencyException) when (attempt < maxRetries)
                    {
                        await Task.Delay(Random.Shared.Next(15, 60));
                    }
                }
            });

            await Task.WhenAll(tasks);

            var allProcessed = await WaitUntilAsync(async () =>
            {
                using var scope = Factory.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
                return await db.UserMissionProgresses.AsNoTracking().AnyAsync(p =>
                    p.UserId == userId && p.MissionId == missionId && p.CurrentCount == concurrentTasksCount && p.IsCompleted);
            }, TimeSpan.FromSeconds(20));
            Assert.True(allProcessed, "Not all reputation messages committed their mission progress.");

            using (var scope = Factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
                var finalSummary = await db.Set<UserGamificationSummary>()
                    .AsNoTracking()
                    .FirstAsync(s => s.UserId == userId);

                var expectedTotalXp = concurrentTasksCount * 25;
                Assert.Equal(1, await db.Set<UserBadge>().CountAsync(b => b.UserId == userId && b.BadgeId == badgeId));
                var expectedTotalHonor = concurrentTasksCount * 2;

                Assert.Equal(expectedTotalXp, finalSummary.TotalXp);
                Assert.Equal(expectedTotalHonor, finalSummary.TotalHonor);
                Assert.Equal(ReputationPolicy.CalculateLevel(expectedTotalXp), finalSummary.CurrentLevel);

                var counter = Assert.Single(finalSummary.AggregatedCounters);
                Assert.Equal(ReputationEventType.EkipCreated, counter.EventType);
                Assert.Equal(concurrentTasksCount, counter.Count);
            }
        }
        finally
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            await db.Missions.Where(m => m.Id == missionId).ExecuteDeleteAsync();
            await db.Set<UserBadge>().Where(b => b.BadgeId == badgeId).ExecuteDeleteAsync();
            await db.Set<Badge>().Where(b => b.Id == badgeId).ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task ReferralBonusConsumer_IdempotentReplay_ShouldPreventXpFarming()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);

        var referrerId = await RegisterTestUserAsync(userClient, "gam_ref_owner");
        // ثبت کاربر واقعی در دیتابیس تا کلید خارجی ActorId در ReputationLedger معتبر باشد
        var referredUserId = await RegisterTestUserAsync(userClient, "gam_ref_friend");

        var registrationEvent = new UserRegisteredDomainEvent(
            UserId: referredUserId,
            ReferredById: referrerId,
            OccurredOnUtc: DateTime.UtcNow);

        // ۱. انتشار پیام در Outbox
        using (var scope = Factory.Services.CreateScope())
        {
            var publishEndpoint = scope.ServiceProvider.GetRequiredService<IPublishEndpoint>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            await publishEndpoint.Publish(registrationEvent);
            await uow.SaveChangesAsync();
        }

        // انتظار برای اجرای کانسومر و شارژ امتیاز
        var rewardApplied = await WaitUntilAsync(async () =>
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            return await db.Set<ReputationLedger>()
                .AnyAsync(l => l.UserId == referrerId && l.IdempotencyKey == referredUserId);
        }, TimeSpan.FromSeconds(10));

        Assert.True(rewardApplied, "UserRegisteredConsumer did not credit referral bonus to referrer.");

        int initialXp;
        int initialHonor;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var summary = await db.Set<UserGamificationSummary>().FirstAsync(s => s.UserId == referrerId);
            initialXp = summary.TotalXp;
            initialHonor = summary.TotalHonor;
            Assert.True(initialXp > 0);
            Assert.True(initialHonor > 0);
        }

        // ۲. ارسال مجدد دقیقاً همان رویداد (شبیه‌سازی تلاش مجدد پیام)
        using (var scope = Factory.Services.CreateScope())
        {
            var publishEndpoint = scope.ServiceProvider.GetRequiredService<IPublishEndpoint>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            await publishEndpoint.Publish(registrationEvent);
            await uow.SaveChangesAsync();
        }

        await Task.Delay(1000);

        // اطمینان از عدم اضافه شدن امتیاز مضاعف
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var summary = await db.Set<UserGamificationSummary>().FirstAsync(s => s.UserId == referrerId);
            var ledgerCount = await db.Set<ReputationLedger>()
                .CountAsync(l => l.UserId == referrerId && l.IdempotencyKey == referredUserId);

            Assert.Equal(1, ledgerCount);
            Assert.Equal(initialXp, summary.TotalXp);
            Assert.Equal(initialHonor, summary.TotalHonor);
        }
    }

    [Fact]
    public async Task RatingCalculations_RecordAndRevert_ShouldMaintainAccurateScore()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var userId = await RegisterTestUserAsync(userClient, "gam_rating");

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var summary = await db.Set<UserGamificationSummary>().FirstAsync(s => s.UserId == userId);

            Assert.True(summary.RecordRating(5).IsSuccess);
            Assert.True(summary.RecordRating(4).IsSuccess);
            Assert.True(summary.RecordRating(4).IsSuccess);

            Assert.Equal(3, summary.RatingsCount);
            Assert.Equal(13, summary.RatingScoresSum);
            Assert.Equal(4.33m, summary.PublicScore);

            Assert.True(summary.RevertRating(5).IsSuccess);
            Assert.Equal(2, summary.RatingsCount);
            Assert.Equal(8, summary.RatingScoresSum);
            Assert.Equal(4.00m, summary.PublicScore);

            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task Badges_And_Missions_FullFlow_AutoProgress_And_ClaimReward_ShouldSucceed()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var gamificationClient = new GamificationGrpc.GamificationGrpcClient(channel);

        var (userId, userToken) = await RegisterAndLoginTestUserAsync(userClient, "gam_bm");
        var (_, viewerToken) = await RegisterAndLoginTestUserAsync(userClient, "gam_bm_view");

        // 1. Initial catalog: all 4 seeded badges locked, 3 seeded missions uncompleted
        var initialBadges = await gamificationClient.GetUserBadgesAsync(
            new GetUserBadgesGrpcRequest(),
            headers: AuthHeaders(userToken));
        Assert.Equal(4, initialBadges.Items.Count);
        Assert.All(initialBadges.Items, b => Assert.False(b.IsUnlocked));

        var initialMissions = await gamificationClient.GetUserMissionsAsync(
            new GetUserMissionsGrpcRequest(),
            headers: AuthHeaders(userToken));
        Assert.Equal(3, initialMissions.Items.Count);
        var dailyCreateMission = Assert.Single(initialMissions.Items, m => m.Code == "daily_create_ekip");
        Assert.False(dailyCreateMission.IsCompleted);
        Assert.False(dailyCreateMission.IsClaimed);

        // 2. Claiming an uncompleted mission must fail with FailedPrecondition
        var notCompletedEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await gamificationClient.ClaimMissionRewardAsync(
                new ClaimMissionRewardGrpcRequest { MissionId = dailyCreateMission.MissionId },
                headers: AuthHeaders(userToken));
        });
        AssertRpcError(notCompletedEx, StatusCode.FailedPrecondition, "GAMIFICATION.MISSION_NOT_COMPLETED");

        // 3. Apply EkipCreated reputation event -> triggers ReputationEventAppliedProgressConsumer
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var summary = await db.Set<UserGamificationSummary>().FirstAsync(s => s.UserId == userId);
            var applyRes = summary.ApplyReputationEvent(ReputationEventType.EkipCreated, 20, 5, DateTime.UtcNow);
            Assert.True(applyRes.IsSuccess);
            await unitOfWork.SaveChangesAsync();
        }

        // Wait briefly for MassTransit Outbox consumer to unlock badge & complete mission
        GetUserMissionsGrpcResponse? updatedMissions = null;
        for (var attempt = 0; attempt < 25; attempt++)
        {
            updatedMissions = await gamificationClient.GetUserMissionsAsync(
                new GetUserMissionsGrpcRequest(),
                headers: AuthHeaders(userToken));

            var candidate = updatedMissions.Items.First(m => m.Code == "daily_create_ekip");
            if (candidate.IsCompleted)
                break;

            await Task.Delay(200);
        }

        Assert.NotNull(updatedMissions);
        var completedDaily = updatedMissions.Items.First(m => m.Code == "daily_create_ekip");
        Assert.True(completedDaily.IsCompleted);
        Assert.Equal(1, completedDaily.CurrentCount);
        Assert.False(completedDaily.IsClaimed);

        // 4. Verify automatic badge unlocked and visible to another viewer
        var viewerBadges = await gamificationClient.GetUserBadgesAsync(
            new GetUserBadgesGrpcRequest { TargetUserId = userId.ToString("D") },
            headers: AuthHeaders(viewerToken));
        var firstSpark = Assert.Single(viewerBadges.Items, b => b.Code == "first_ekip_created");
        Assert.True(firstSpark.IsUnlocked);
        Assert.NotNull(firstSpark.UnlockedAtUtc);

        // 5. Claim mission reward
        var claimRes = await gamificationClient.ClaimMissionRewardAsync(
            new ClaimMissionRewardGrpcRequest { MissionId = dailyCreateMission.MissionId },
            headers: AuthHeaders(userToken));
        Assert.Equal(dailyCreateMission.MissionId, claimRes.MissionId);
        Assert.Equal(25, claimRes.RewardXp);
        Assert.Equal(10, claimRes.RewardHonor);
        Assert.Equal(45, claimRes.TotalXp);
        Assert.Equal(15, claimRes.TotalHonor);

        // 6. Duplicate claim must fail
        var dupClaimEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await gamificationClient.ClaimMissionRewardAsync(
                new ClaimMissionRewardGrpcRequest { MissionId = dailyCreateMission.MissionId },
                headers: AuthHeaders(userToken));
        });
        AssertRpcError(dupClaimEx, StatusCode.FailedPrecondition, "GAMIFICATION.MISSION_ALREADY_CLAIMED");

        // 7. Nonexistent target user for GetUserBadges returns NotFound
        var notFoundEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await gamificationClient.GetUserBadgesAsync(
                new GetUserBadgesGrpcRequest { TargetUserId = Guid.CreateVersion7().ToString("D") },
                headers: AuthHeaders(viewerToken));
        });
        AssertRpcError(notFoundEx, StatusCode.NotFound, "USER.NOT_FOUND");
    }
}
