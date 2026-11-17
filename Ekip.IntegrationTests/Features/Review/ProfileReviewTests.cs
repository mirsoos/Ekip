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
    private async Task<(Guid EkipId, Guid HostId, Guid CheckedInParticipantId, Guid RegisteredOnlyParticipantId, Guid StrangerId)>
        SetupCheckedInEkipScenarioAsync(
            UserGrpc.UserGrpcClient userClient,
            EkipGrpc.EkipGrpcClient ekipClient,
            EkipApplicationGrpc.EkipApplicationGrpcClient applicationClient)
    {
        var nowUtc = DateTime.UtcNow;
        var cityId = await GetOrCreateTestCityIdAsync();

        var hostId = await RegisterTestUserAsync(userClient, "rev_host");
        var checkedInId = await RegisterTestUserAsync(userClient, "rev_checked");
        var notCheckedInId = await RegisterTestUserAsync(userClient, "rev_absent");
        var strangerId = await RegisterTestUserAsync(userClient, "rev_stranger");

        const double exactLat = 35.7760;
        const double exactLon = 51.4110;

        var createRequest = new CreateEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            CreatorId = hostId.ToString("D"),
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

        var ekipId = Guid.Parse((await ekipClient.CreateEkipAsync(createRequest)).EkipId);

        await applicationClient.ApplyToEkipAsync(new ApplyToEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            ApplicantId = checkedInId.ToString("D"),
            JoinType = (int)EkipComposition.Solo,
            IntroNote = "CheckedIn participant applying."
        });

        await applicationClient.ApplyToEkipAsync(new ApplyToEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            ApplicantId = notCheckedInId.ToString("D"),
            JoinType = (int)EkipComposition.Solo,
            IntroNote = "Absent participant applying."
        });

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
            UserId = hostId.ToString("D"),
            Latitude = exactLat,
            Longitude = exactLon
        });

        await ekipClient.CheckInMemberAsync(new CheckInMemberGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            UserId = checkedInId.ToString("D"),
            Latitude = exactLat,
            Longitude = exactLon
        });

        return (ekipId, hostId, checkedInId, notCheckedInId, strangerId);
    }

    [Fact]
    public async Task SubmitProfileReview_SecurityAndAntiFraudGuards_ShouldStrictlyReject()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var ekipClient = new EkipGrpc.EkipGrpcClient(channel);
        var applicationClient = new EkipApplicationGrpc.EkipApplicationGrpcClient(channel);
        var reviewClient = new ProfileReviewGrpc.ProfileReviewGrpcClient(channel);

        var (ekipId, hostId, checkedInId, absentId, strangerId) =
            await SetupCheckedInEkipScenarioAsync(userClient, ekipClient, applicationClient);

        var badInputEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await reviewClient.SubmitProfileReviewAsync(new SubmitProfileReviewGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                EkipId = "invalid-guid",
                AuthorUserId = hostId.ToString("D"),
                TargetUserId = checkedInId.ToString("D"),
                Score = 6
            });
        });
        AssertRpcError(badInputEx, StatusCode.InvalidArgument, "REVIEW.INVALID_EKIP_ID");
        AssertRpcError(badInputEx, StatusCode.InvalidArgument, "REVIEW.INVALID_SCORE");

        var selfEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await reviewClient.SubmitProfileReviewAsync(new SubmitProfileReviewGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                EkipId = ekipId.ToString("D"),
                AuthorUserId = hostId.ToString("D"),
                TargetUserId = hostId.ToString("D"),
                Score = 5
            });
        });
        AssertRpcError(selfEx, StatusCode.InvalidArgument, "REVIEW.SELF_REVIEW_NOT_ALLOWED");

        var strangerEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await reviewClient.SubmitProfileReviewAsync(new SubmitProfileReviewGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                EkipId = ekipId.ToString("D"),
                AuthorUserId = strangerId.ToString("D"),
                TargetUserId = checkedInId.ToString("D"),
                Score = 5
            });
        });
        AssertRpcError(strangerEx, StatusCode.PermissionDenied, "REVIEW.AUTHOR_NOT_CHECKED_IN");

        var absentAuthorEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await reviewClient.SubmitProfileReviewAsync(new SubmitProfileReviewGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                EkipId = ekipId.ToString("D"),
                AuthorUserId = absentId.ToString("D"),
                TargetUserId = hostId.ToString("D"),
                Score = 4
            });
        });
        AssertRpcError(absentAuthorEx, StatusCode.PermissionDenied, "REVIEW.AUTHOR_NOT_CHECKED_IN");

        var absentTargetEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await reviewClient.SubmitProfileReviewAsync(new SubmitProfileReviewGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                EkipId = ekipId.ToString("D"),
                AuthorUserId = hostId.ToString("D"),
                TargetUserId = absentId.ToString("D"),
                Score = 1
            });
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

        var (ekipId, hostId, checkedInId, _, _) =
            await SetupCheckedInEkipScenarioAsync(userClient, ekipClient, applicationClient);

        var req1 = new SubmitProfileReviewGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            AuthorUserId = hostId.ToString("D"),
            TargetUserId = checkedInId.ToString("D"),
            Score = 5
        };

        var res1 = await reviewClient.SubmitProfileReviewAsync(req1);
        var res1Replay = await reviewClient.SubmitProfileReviewAsync(req1);
        Assert.Equal(res1.ReviewId, res1Replay.ReviewId);
        var review1Id = Guid.Parse(res1.ReviewId);

        var dupEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await reviewClient.SubmitProfileReviewAsync(new SubmitProfileReviewGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                EkipId = ekipId.ToString("D"),
                AuthorUserId = hostId.ToString("D"),
                TargetUserId = checkedInId.ToString("D"),
                Score = 4
            });
        });
        AssertRpcError(dupEx, StatusCode.FailedPrecondition, "REVIEW.ALREADY_EXISTS");

        var ratingApplied = await WaitUntilAsync(async () =>
        {
            var history = await gamificationClient.GetReputationHistoryAsync(new GetReputationHistoryGrpcRequest
            {
                UserId = checkedInId.ToString("D"),
                PageSize = 10
            });
            return history.Items.Count == 1;
        }, TimeSpan.FromSeconds(15));

        Assert.True(ratingApplied, "Timed out waiting for ProfileReviewSubmittedConsumer.");

        var targetProfile = await userClient.GetUserProfileAsync(new GetUserProfileGrpcRequest
        {
            UserId = checkedInId.ToString("D")
        });
        Assert.Equal(1, targetProfile.RatingsCount);
        Assert.Equal(5.0, targetProfile.PublicScore);
        Assert.Equal(20, targetProfile.TotalXp);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var summary = await db.Set<UserGamificationSummary>().SingleAsync(s => s.UserId == checkedInId);
            Assert.Equal(5, summary.TotalHonor);

            var ledger = await db.Set<ReputationLedger>().SingleAsync(l => l.UserId == checkedInId);
            Assert.Equal(ReputationEventType.UserRated, ledger.EventType);
            Assert.Equal(20, ledger.XpDelta);
            Assert.Equal(5, ledger.HonorDelta);
            Assert.Equal(review1Id, ledger.ReferenceEntityId);
        }

        var res2 = await reviewClient.SubmitProfileReviewAsync(new SubmitProfileReviewGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            AuthorUserId = checkedInId.ToString("D"),
            TargetUserId = hostId.ToString("D"),
            Score = 1,
            CommentText = "Great meetup overall, slight delay at start."
        });
        var review2Id = Guid.Parse(res2.ReviewId);

        await Task.Delay(1500);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var pendingReview = await db.Set<ProfileReview>().SingleAsync(r => r.Id == review2Id);
            Assert.Equal(ProfileReviewModerationStatus.PendingByAI, pendingReview.ModerationStatus);

            var hostSummaryBeforeModeration = await db.Set<UserGamificationSummary>().SingleAsync(s => s.UserId == hostId);
            Assert.Equal(0, hostSummaryBeforeModeration.RatingsCount);
            Assert.Equal(0m, hostSummaryBeforeModeration.PublicScore);
            Assert.Equal(0, hostSummaryBeforeModeration.TotalHonor);
        }

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var review = await db.Set<ProfileReview>().SingleAsync(r => r.Id == review2Id);
            var modResult = review.ApplyAiModerationResult(
                toxicityScore: 0.08m,
                approveThreshold: 0.30m,
                rejectThreshold: 0.70m,
                utcNow: DateTime.UtcNow);

            Assert.True(modResult.IsSuccess);
            await uow.SaveChangesAsync();
        }

        var moderationProcessed = await WaitUntilAsync(async () =>
        {
            var history = await gamificationClient.GetReputationHistoryAsync(new GetReputationHistoryGrpcRequest
            {
                UserId = hostId.ToString("D"),
                PageSize = 10
            });
            return history.Items.Count == 1;
        }, TimeSpan.FromSeconds(15));

        Assert.True(moderationProcessed, "Timed out waiting for ProfileReviewModerationCompletedConsumer.");

        var hostProfileAfter = await userClient.GetUserProfileAsync(new GetUserProfileGrpcRequest
        {
            UserId = hostId.ToString("D")
        });
        Assert.Equal(1, hostProfileAfter.RatingsCount);
        Assert.Equal(1.0, hostProfileAfter.PublicScore);
        Assert.Equal(0, hostProfileAfter.TotalXp);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var hostSummaryAfter = await db.Set<UserGamificationSummary>().SingleAsync(s => s.UserId == hostId);
            Assert.Equal(-5, hostSummaryAfter.TotalHonor);
        }
    }
}