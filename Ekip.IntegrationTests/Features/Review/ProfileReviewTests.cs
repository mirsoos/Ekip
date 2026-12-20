using Ekip.Api.Grpc.Ekip;
using Ekip.Api.Grpc.EkipApplication;
using Ekip.Api.Grpc.Gamification;
using Ekip.Api.Grpc.Review;
using Ekip.Api.Grpc.User;
using Ekip.Application.Interfaces;
using Ekip.Domain.Entities.Gamification;
using Ekip.Domain.Entities.Review;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Enums.Gamification;
using Ekip.Domain.Enums.Review;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ekip.IntegrationTests.Features.Review;

[Collection("IntegrationTests")]
public sealed class ProfileReviewTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    private async Task<(
        Guid EkipId,
        (Guid Id, string Token) Host,
        (Guid Id, string Token) CheckedIn,
        (Guid Id, string Token) Absent,
        (Guid Id, string Token) Stranger)>
        SetupCheckedInEkipScenarioAsync(
            UserGrpc.UserGrpcClient userClient,
            EkipGrpc.EkipGrpcClient ekipClient,
            EkipApplicationGrpc.EkipApplicationGrpcClient applicationClient)
    {
        var nowUtc = DateTime.UtcNow;
        var cityId = await GetOrCreateTestCityIdAsync();

        var host = await RegisterAndLoginTestUserAsync(userClient, "rev_host");
        var checkedIn = await RegisterAndLoginTestUserAsync(userClient, "rev_checked");
        var absent = await RegisterAndLoginTestUserAsync(userClient, "rev_absent");
        var stranger = await RegisterAndLoginTestUserAsync(userClient, "rev_stranger");

        const double exactLat = 35.7760;
        const double exactLon = 51.4110;

        var createRequest = new CreateEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Title = "Review Verification Meetup",
            Description = "Meetup for testing GPS check-in prerequisites before reviewing.",
            Category = (int)EkipCategory.Entertainment,
            SubCategory = "Cafe",
            CityId = cityId.ToString("D"),
            LocationName = "Mellat Cafe",
            AddressDetail = "Valiasr Ave, No 12",
            Latitude = exactLat,
            Longitude = exactLon,
            IsDetailsPrivate = false,
            HostComposition = (int)EkipComposition.Solo,
            MinMembers = 2,
            MaxMembers = 4,
            EventDateTimeUtc = nowUtc.AddDays(2).ToString("O"),
            JoinDeadlineUtc = nowUtc.AddDays(1).ToString("O"),
            DurationHours = 3.0,
            TargetGender = (int)EkipTargetGender.Any,
            IsAutoAccept = true
        };
        createRequest.AllowedJoinTypes.Add((int)EkipComposition.Solo);

        var ekipId = Guid.Parse((await ekipClient.CreateEkipAsync(
            createRequest,
            headers: AuthHeaders(host.AccessToken))).EkipId);

        await applicationClient.ApplyToEkipAsync(new ApplyToEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            JoinType = (int)EkipComposition.Solo,
            IntroNote = "CheckedIn participant applying."
        }, headers: AuthHeaders(checkedIn.AccessToken));

        await applicationClient.ApplyToEkipAsync(new ApplyToEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            JoinType = (int)EkipComposition.Solo,
            IntroNote = "Absent participant applying."
        }, headers: AuthHeaders(absent.AccessToken));

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE ekip SET event_date_time_utc = {nowUtc.AddHours(-1)} WHERE id = {ekipId}");
        }

        await ekipClient.CheckInMemberAsync(new CheckInMemberGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            Latitude = exactLat,
            Longitude = exactLon
        }, headers: AuthHeaders(host.AccessToken));

        await ekipClient.CheckInMemberAsync(new CheckInMemberGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            Latitude = exactLat,
            Longitude = exactLon
        }, headers: AuthHeaders(checkedIn.AccessToken));

        return (ekipId, host, checkedIn, absent, stranger);
    }

    [Fact]
    public async Task SubmitProfileReview_SecurityAndAntiFraudGuards_ShouldStrictlyReject()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var ekipClient = new EkipGrpc.EkipGrpcClient(channel);
        var applicationClient = new EkipApplicationGrpc.EkipApplicationGrpcClient(channel);
        var reviewClient = new ProfileReviewGrpc.ProfileReviewGrpcClient(channel);

        var (ekipId, host, checkedIn, absent, stranger) =
            await SetupCheckedInEkipScenarioAsync(userClient, ekipClient, applicationClient);

        var unauthEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await reviewClient.SubmitProfileReviewAsync(new SubmitProfileReviewGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                EkipId = ekipId.ToString("D"),
                TargetUserId = checkedIn.Id.ToString("D"),
                Score = 5
            });
        });
        Assert.Equal(StatusCode.Unauthenticated, unauthEx.StatusCode);

        var badInputEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await reviewClient.SubmitProfileReviewAsync(new SubmitProfileReviewGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                EkipId = "invalid-guid",
                TargetUserId = checkedIn.Id.ToString("D"),
                Score = 6
            }, headers: AuthHeaders(host.Token));
        });
        AssertRpcError(badInputEx, StatusCode.InvalidArgument, "REVIEW.INVALID_EKIP_ID");
        AssertRpcError(badInputEx, StatusCode.InvalidArgument, "REVIEW.INVALID_SCORE");

        var selfEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await reviewClient.SubmitProfileReviewAsync(new SubmitProfileReviewGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                EkipId = ekipId.ToString("D"),
                TargetUserId = host.Id.ToString("D"),
                Score = 5
            }, headers: AuthHeaders(host.Token));
        });
        AssertRpcError(selfEx, StatusCode.InvalidArgument, "REVIEW.SELF_REVIEW_NOT_ALLOWED");

        var strangerEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await reviewClient.SubmitProfileReviewAsync(new SubmitProfileReviewGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                EkipId = ekipId.ToString("D"),
                TargetUserId = checkedIn.Id.ToString("D"),
                Score = 5
            }, headers: AuthHeaders(stranger.Token));
        });
        AssertRpcError(strangerEx, StatusCode.PermissionDenied, "REVIEW.AUTHOR_NOT_CHECKED_IN");

        var absentAuthorEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await reviewClient.SubmitProfileReviewAsync(new SubmitProfileReviewGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                EkipId = ekipId.ToString("D"),
                TargetUserId = host.Id.ToString("D"),
                Score = 4
            }, headers: AuthHeaders(absent.Token));
        });
        AssertRpcError(absentAuthorEx, StatusCode.PermissionDenied, "REVIEW.AUTHOR_NOT_CHECKED_IN");

        var absentTargetEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await reviewClient.SubmitProfileReviewAsync(new SubmitProfileReviewGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                EkipId = ekipId.ToString("D"),
                TargetUserId = absent.Id.ToString("D"),
                Score = 1
            }, headers: AuthHeaders(host.Token));
        });
        AssertRpcError(absentTargetEx, StatusCode.FailedPrecondition, "REVIEW.TARGET_NOT_CHECKED_IN");
    }

    [Fact]
    public async Task SubmitProfileReview_FullFlow_GamificationConsumer_And_AiModerationGate_ShouldSucceed()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var ekipClient = new EkipGrpc.EkipGrpcClient(channel);
        var applicationClient = new EkipApplicationGrpc.EkipApplicationGrpcClient(channel);
        var reviewClient = new ProfileReviewGrpc.ProfileReviewGrpcClient(channel);
        var gamificationClient = new GamificationGrpc.GamificationGrpcClient(channel);

        var (ekipId, host, checkedIn, _, _) =
            await SetupCheckedInEkipScenarioAsync(userClient, ekipClient, applicationClient);

        var req1 = new SubmitProfileReviewGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            TargetUserId = checkedIn.Id.ToString("D"),
            Score = 5
        };

        var res1 = await reviewClient.SubmitProfileReviewAsync(req1, headers: AuthHeaders(host.Token));
        var res1Replay = await reviewClient.SubmitProfileReviewAsync(req1, headers: AuthHeaders(host.Token));
        Assert.Equal(res1.ReviewId, res1Replay.ReviewId);
        var review1Id = Guid.Parse(res1.ReviewId);

        var dupEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await reviewClient.SubmitProfileReviewAsync(new SubmitProfileReviewGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                EkipId = ekipId.ToString("D"),
                TargetUserId = checkedIn.Id.ToString("D"),
                Score = 4
            }, headers: AuthHeaders(host.Token));
        });
        AssertRpcError(dupEx, StatusCode.FailedPrecondition, "REVIEW.ALREADY_EXISTS");

        var ratingApplied = await WaitUntilAsync(async () =>
        {
            var history = await gamificationClient.GetReputationHistoryAsync(new GetReputationHistoryGrpcRequest
            {
                PageSize = 10
            }, headers: AuthHeaders(checkedIn.Token));
            return history.Items.Count == 1;
        }, TimeSpan.FromSeconds(15));

        Assert.True(ratingApplied, "Timed out waiting for ProfileReviewSubmittedConsumer.");

        var targetProfile = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = checkedIn.Id.ToString("D") },
            headers: AuthHeaders(host.Token));
        Assert.Equal(1, targetProfile.RatingsCount);
        Assert.Equal(5.0, targetProfile.PublicScore);
        Assert.Equal(20, targetProfile.TotalXp);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var summary = await db.Set<UserGamificationSummary>().SingleAsync(s => s.UserId == checkedIn.Id);
            Assert.Equal(5, summary.TotalHonor);

            var ledger = await db.Set<ReputationLedger>().SingleAsync(l => l.UserId == checkedIn.Id);
            Assert.Equal(ReputationEventType.UserRated, ledger.EventType);
            Assert.Equal(20, ledger.XpDelta);
            Assert.Equal(5, ledger.HonorDelta);
            Assert.Equal(review1Id, ledger.ReferenceEntityId);
        }

        var res2 = await reviewClient.SubmitProfileReviewAsync(new SubmitProfileReviewGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            TargetUserId = host.Id.ToString("D"),
            Score = 1,
            CommentText = "Great meetup overall, toxic-escalate slight delay at start."
        }, headers: AuthHeaders(checkedIn.Token));
        var review2Id = Guid.Parse(res2.ReviewId);

        var escalatedReview = await WaitUntilAsync(async () =>
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            return await db.Set<ProfileReview>()
                .AnyAsync(r => r.Id == review2Id && r.ModerationStatus == ProfileReviewModerationStatus.EscalatedToAdmin);
        }, TimeSpan.FromSeconds(15));
        Assert.True(escalatedReview, "Timed out waiting for ProfileReviewTextModerationConsumer.");

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var hostSummaryBeforeModeration = await db.Set<UserGamificationSummary>().SingleAsync(s => s.UserId == host.Id);
            Assert.Equal(0, hostSummaryBeforeModeration.RatingsCount);
            Assert.Equal(0m, hostSummaryBeforeModeration.PublicScore);
            Assert.Equal(0, hostSummaryBeforeModeration.TotalHonor);
        }

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var review = await db.Set<ProfileReview>().SingleAsync(r => r.Id == review2Id);
            var modResult = review.ModerateByAdmin(approve: true, utcNow: DateTime.UtcNow);

            Assert.True(modResult.IsSuccess);
            await uow.SaveChangesAsync();
        }

        var moderationProcessed = await WaitUntilAsync(async () =>
        {
            var history = await gamificationClient.GetReputationHistoryAsync(new GetReputationHistoryGrpcRequest
            {
                PageSize = 10
            }, headers: AuthHeaders(host.Token));
            return history.Items.Count == 1;
        }, TimeSpan.FromSeconds(15));

        Assert.True(moderationProcessed, "Timed out waiting for ProfileReviewModerationCompletedConsumer.");

        var hostProfileAfter = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = host.Id.ToString("D") },
            headers: AuthHeaders(checkedIn.Token));
        Assert.Equal(1, hostProfileAfter.RatingsCount);
        Assert.Equal(1.0, hostProfileAfter.PublicScore);
        Assert.Equal(0, hostProfileAfter.TotalXp);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var hostSummaryAfter = await db.Set<UserGamificationSummary>().SingleAsync(s => s.UserId == host.Id);
            Assert.Equal(-5, hostSummaryAfter.TotalHonor);
        }
    }
}