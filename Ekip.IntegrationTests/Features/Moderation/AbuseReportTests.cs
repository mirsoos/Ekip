using Ekip.Api.Grpc.Admin;
using Ekip.Api.Grpc.Moderation;
using Ekip.Api.Grpc.Notification;
using Ekip.Api.Grpc.User;
using Ekip.Application.Caching;
using Ekip.Domain.Entities.Moderation;
using Ekip.Domain.Enums.Admin;
using Ekip.Domain.Enums.Moderation;
using Ekip.Domain.Enums.Notification;
using Ekip.Domain.Errors.Moderation;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;
using Xunit;
using NotificationEntity = Ekip.Domain.Entities.Notification.Notification;

namespace Ekip.IntegrationTests.Features.Moderation;

[Collection("IntegrationTests")]
public sealed class AbuseReportTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task SubmitAbuseReport_DualLayerIdempotency_RedisEvictionFallback_And_ScopedPerReporter_ShouldBeBulletproof()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var moderationClient = new ModerationGrpc.ModerationGrpcClient(channel);

        var (reporterA, tokenA) = await RegisterAndLoginTestUserAsync(userClient, "mod_rep_a");
        var (_, tokenB) = await RegisterAndLoginTestUserAsync(userClient, "mod_rep_b");
        var targetUser = await RegisterTestUserAsync(userClient, "mod_target");

        var sharedIdempotencyKey = Guid.CreateVersion7();
        var evidence1 = Guid.CreateVersion7();
        var evidence2 = Guid.CreateVersion7();

        var requestA = new SubmitAbuseReportGrpcRequest
        {
            IdempotencyKey = sharedIdempotencyKey.ToString("D"),
            TargetId = targetUser.ToString("D"),
            TargetType = (int)ReportTargetType.UserProfile,
            Reason = (int)ReportReasonCategory.Harassment,
            Description = "Repeated abusive messages in group chat."
        };
        requestA.EvidenceMediaAssetIds.Add(evidence1.ToString("D"));
        requestA.EvidenceMediaAssetIds.Add(evidence1.ToString("D")); // duplicate should be deduplicated
        requestA.EvidenceMediaAssetIds.Add(evidence2.ToString("D"));

        // 1st submit -> creates report
        var res1 = await moderationClient.SubmitAbuseReportAsync(requestA, headers: AuthHeaders(tokenA));
        // 2nd submit -> hits Redis cache
        var res2 = await moderationClient.SubmitAbuseReportAsync(requestA, headers: AuthHeaders(tokenA));
        Assert.Equal(res1.ReportId, res2.ReportId);

        // Evict Redis idempotency cache to simulate failover / TTL expiration
        using (var redisScope = Factory.Services.CreateScope())
        {
            var redis = redisScope.ServiceProvider.GetRequiredService<IConnectionMultiplexer>().GetDatabase();
            await redis.KeyDeleteAsync(RedisSchemaKey.SubmitAbuseReportIdempotency(reporterA, sharedIdempotencyKey));
        }

        // 3rd submit -> hits PostgreSQL (reporter_id, idempotency_key) fallback cleanly without 23505
        var res3 = await moderationClient.SubmitAbuseReportAsync(requestA, headers: AuthHeaders(tokenA));
        Assert.Equal(res1.ReportId, res3.ReportId);

        // reporterB using the SAME IdempotencyKey succeeds independently (scoped per reporter)
        var resB = await moderationClient.SubmitAbuseReportAsync(new SubmitAbuseReportGrpcRequest
        {
            IdempotencyKey = sharedIdempotencyKey.ToString("D"),
            TargetId = targetUser.ToString("D"),
            TargetType = (int)ReportTargetType.UserProfile,
            Reason = (int)ReportReasonCategory.Spam,
            Description = "Independent report with identical key."
        }, headers: AuthHeaders(tokenB));
        Assert.NotEqual(res1.ReportId, resB.ReportId);

        using var dbScope = Factory.Services.CreateScope();
        var db = dbScope.ServiceProvider.GetRequiredService<EkipDbContext>();

        var reportA = await db.Set<AbuseReport>().SingleAsync(r => r.Id == Guid.Parse(res1.ReportId));
        Assert.Equal(AbuseReportStatus.Submitted, reportA.Status);
        Assert.Equal(2, reportA.EvidenceMediaAssetIds.Count);
    }

    [Fact]
    public async Task ResolveAbuseReport_ConcurrentAdminStorm_ShouldResolveStrictlyOnce_EmitSingleNotification_And_EnforceGuards()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var adminClient = new AdminGrpc.AdminGrpcClient(channel);
        var moderationClient = new ModerationGrpc.ModerationGrpcClient(channel);
        var notifClient = new NotificationGrpc.NotificationGrpcClient(channel);

        var (reporter, reporterToken) = await RegisterAndLoginTestUserAsync(userClient, "mod_conc_rep");
        var target = await RegisterTestUserAsync(userClient, "mod_conc_tgt");
        var (adminId, moderatorToken) = await SeedAndLoginMfaAdminAsync(adminClient, AdminRole.Moderator);

        var submitRes = await moderationClient.SubmitAbuseReportAsync(new SubmitAbuseReportGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            TargetId = target.ToString("D"),
            TargetType = (int)ReportTargetType.UserProfile,
            Reason = (int)ReportReasonCategory.FakeProfile,
            Description = "Suspected impersonation profile."
        }, headers: AuthHeaders(reporterToken));
        var reportId = Guid.Parse(submitRes.ReportId);

        // Fire 8 concurrent ResolveAbuseReport calls competing under PostgreSQL FOR UPDATE
        var tasks = Enumerable.Range(0, 8).Select(async idx =>
        {
            try
            {
                var res = await moderationClient.ResolveAbuseReportAsync(new ResolveAbuseReportGrpcRequest
                {
                    ReportId = reportId.ToString("D"),
                    PenalizeTarget = true,
                    AdminNote = $"Verified violation by moderator #{idx}."
                }, headers: AuthHeaders(moderatorToken));
                return res.Success;
            }
            catch (RpcException ex) when (ex.StatusCode == StatusCode.FailedPrecondition)
            {
                AssertRpcError(ex, StatusCode.FailedPrecondition, ModerationErrors.InvalidStatusTransition.Code);
                return false;
            }
        });

        var outcomes = await Task.WhenAll(tasks);

        // Strictly 1 admin wins; 7 get clean InvalidStatusTransition (Zero xmin/500 crashes!)
        Assert.Equal(1, outcomes.Count(ok => ok));
        Assert.Equal(7, outcomes.Count(ok => !ok));

        // Wait for AbuseReportResolvedNotificationConsumer to deliver exactly 1 notification
        var notifArrived = await WaitUntilAsync(async () =>
        {
            var res = await notifClient.GetUserNotificationsAsync(
                new GetUserNotificationsGrpcRequest { UnreadOnly = true },
                headers: AuthHeaders(reporterToken));
            return res.Items.Any(n =>
                n.Type == (int)NotificationType.AbuseReportStatusUpdated &&
                n.ReferenceEntityId == reportId.ToString("D"));
        }, TimeSpan.FromSeconds(10));

        Assert.True(notifArrived, "AbuseReportResolvedNotificationConsumer did not deliver notification.");

        using (var dbScope = Factory.Services.CreateScope())
        {
            var db = dbScope.ServiceProvider.GetRequiredService<EkipDbContext>();

            var resolvedReport = await db.Set<AbuseReport>().SingleAsync(r => r.Id == reportId);
            Assert.Equal(AbuseReportStatus.ResolvedPenalized, resolvedReport.Status);
            Assert.Equal(adminId, resolvedReport.ResolvedByAdminId);
            Assert.NotNull(resolvedReport.ResolvedAtUtc);

            var notifCount = await db.Set<NotificationEntity>()
                .CountAsync(n => n.RecipientId == reporter && n.ReferenceEntityId == reportId);
            Assert.Equal(1, notifCount);
        }

        // Validation & boundary guards
        var selfReportEx = await Assert.ThrowsAsync<RpcException>(() =>
            moderationClient.SubmitAbuseReportAsync(new SubmitAbuseReportGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                TargetId = reporter.ToString("D"),
                TargetType = (int)ReportTargetType.UserProfile,
                Reason = (int)ReportReasonCategory.Spam
            }, headers: AuthHeaders(reporterToken)).ResponseAsync);
        AssertRpcError(selfReportEx, StatusCode.InvalidArgument, ModerationErrors.CannotReportSelf.Code);

        var badEvidenceReq = new SubmitAbuseReportGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            TargetId = target.ToString("D"),
            TargetType = (int)ReportTargetType.Ekip,
            Reason = (int)ReportReasonCategory.InappropriateContent
        };
        badEvidenceReq.EvidenceMediaAssetIds.Add("not-a-valid-guid");

        var badEvidenceEx = await Assert.ThrowsAsync<RpcException>(() =>
            moderationClient.SubmitAbuseReportAsync(badEvidenceReq, headers: AuthHeaders(reporterToken)).ResponseAsync);
        AssertRpcError(badEvidenceEx, StatusCode.InvalidArgument, ModerationErrors.InvalidEvidenceAssetId.Code);

        var tooManyEvidenceReq = new SubmitAbuseReportGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            TargetId = target.ToString("D"),
            TargetType = (int)ReportTargetType.Ekip,
            Reason = (int)ReportReasonCategory.Scam
        };
        for (var i = 0; i < 6; i++)
            tooManyEvidenceReq.EvidenceMediaAssetIds.Add(Guid.CreateVersion7().ToString("D"));

        var tooManyEx = await Assert.ThrowsAsync<RpcException>(() =>
            moderationClient.SubmitAbuseReportAsync(tooManyEvidenceReq, headers: AuthHeaders(reporterToken)).ResponseAsync);
        AssertRpcError(tooManyEx, StatusCode.InvalidArgument, ModerationErrors.TooManyEvidenceAssets.Code);

        var notFoundResolveEx = await Assert.ThrowsAsync<RpcException>(() =>
            moderationClient.ResolveAbuseReportAsync(new ResolveAbuseReportGrpcRequest
            {
                ReportId = Guid.CreateVersion7().ToString("D"),
                PenalizeTarget = false,
                AdminNote = "No such report exists."
            }, headers: AuthHeaders(moderatorToken)).ResponseAsync);
        AssertRpcError(notFoundResolveEx, StatusCode.NotFound, ModerationErrors.ReportNotFound.Code);
    }
}