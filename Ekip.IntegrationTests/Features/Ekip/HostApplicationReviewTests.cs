using Ekip.Api.Grpc.Ekip;
using Ekip.Api.Grpc.EkipApplication;
using Ekip.Api.Grpc.User;
using Ekip.Domain.Entities.Ekip;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Enums.EkipApplication;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using EkipApplicationEntity = Ekip.Domain.Entities.EkipApplication.EkipApplication;
using EkipEntity = Ekip.Domain.Entities.Ekip.Ekip;

namespace Ekip.IntegrationTests.Features.EkipApplication;

[Collection("IntegrationTests")]
public sealed class HostApplicationReviewTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task HostApprovalAndRejection_WithCapacityLock_AndSecurity_ShouldSucceed()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var ekipClient = new EkipGrpc.EkipGrpcClient(channel);
        var applicationClient = new EkipApplicationGrpc.EkipApplicationGrpcClient(channel);

        var nowUtc = DateTime.UtcNow;
        var cityId = await GetOrCreateTestCityIdAsync();

        var hostId = await RegisterTestUserAsync(userClient, "host_dec");
        var strangerId = await RegisterTestUserAsync(userClient, "stranger");

        const int totalCapacity = 3;
        var createEkipRequest = new CreateEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            CreatorId = hostId.ToString("D"),
            Title = "Manual Review Boardgame Ekip",
            Description = "Host carefully reviews every application.",
            Category = (int)EkipCategory.Entertainment,
            SubCategory = "Boardgames",
            CityId = cityId.ToString("D"),
            LocationName = "Central Cafe",
            AddressDetail = "Talaei Street, No 10",
            Latitude = 35.7100,
            Longitude = 51.4050,
            IsDetailsPrivate = false,
            HostComposition = (int)EkipComposition.Solo,
            MinMembers = 2,
            MaxMembers = totalCapacity,
            EventDateTimeUtc = nowUtc.AddDays(5).ToString("O"),
            JoinDeadlineUtc = nowUtc.AddDays(3).ToString("O"),
            DurationHours = 3.0,
            TargetGender = (int)EkipTargetGender.Any,
            PremiumOnly = false,
            IsAutoAccept = false
        };
        createEkipRequest.AllowedJoinTypes.Add((int)EkipComposition.Solo);

        var ekipResponse = await ekipClient.CreateEkipAsync(createEkipRequest);
        var ekipId = Guid.Parse(ekipResponse.EkipId);

        var applicantTasks = Enumerable.Range(1, 4)
            .Select(i => RegisterTestUserAsync(userClient, $"cand_{i}"));
        var applicantIds = await Task.WhenAll(applicantTasks);

        var app1Id = Guid.Parse((await applicationClient.ApplyToEkipAsync(new ApplyToEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            ApplicantId = applicantIds[0].ToString("D"),
            JoinType = (int)EkipComposition.Solo,
            IntroNote = "Applicant 1 requesting join."
        })).ApplicationId);

        var app2Id = Guid.Parse((await applicationClient.ApplyToEkipAsync(new ApplyToEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            ApplicantId = applicantIds[1].ToString("D"),
            JoinType = (int)EkipComposition.Solo,
            IntroNote = "Applicant 2 requesting join."
        })).ApplicationId);

        var securityException = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await applicationClient.ApproveEkipApplicationAsync(new ApproveEkipApplicationGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                ApplicationId = app1Id.ToString("D"),
                HostUserId = strangerId.ToString("D")
            });
        });
        AssertRpcError(securityException, StatusCode.PermissionDenied, "APPLICATION.UNAUTHORIZED_HOST_ACTION");

        var rejectResponse = await applicationClient.RejectEkipApplicationAsync(new RejectEkipApplicationGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            ApplicationId = app1Id.ToString("D"),
            HostUserId = hostId.ToString("D"),
            Reason = "Profile details did not match our playstyle."
        });
        Assert.True(rejectResponse.Success);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var rejectedApp = await db.Set<EkipApplicationEntity>().SingleAsync(a => a.Id == app1Id);
            Assert.Equal(EkipApplicationStatus.Rejected, rejectedApp.ApplicationStatus);
            Assert.False(await db.Set<EkipMember>().AnyAsync(m => m.EkipId == ekipId && m.UserId == applicantIds[0]));
        }

        var approveResponse = await applicationClient.ApproveEkipApplicationAsync(new ApproveEkipApplicationGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            ApplicationId = app2Id.ToString("D"),
            HostUserId = hostId.ToString("D")
        });
        Assert.True(approveResponse.Success);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var approvedApp = await db.Set<EkipApplicationEntity>().SingleAsync(a => a.Id == app2Id);
            Assert.Equal(EkipApplicationStatus.Approved, approvedApp.ApplicationStatus);

            var ekip = await db.Set<EkipEntity>().SingleAsync(e => e.Id == ekipId);
            Assert.Equal(2, ekip.ApprovedMembersCount);
            Assert.Equal(EkipLifecycleStatus.Published, ekip.LifecycleStatus);

            var member = await db.Set<EkipMember>().SingleAsync(m => m.EkipId == ekipId && m.UserId == applicantIds[1]);
            Assert.Equal(EkipRole.Participant, member.Role);
            Assert.Equal(EkipMembershipStatus.Active, member.MembershipStatus);
            Assert.Equal(app2Id, member.ApplicationId);
        }

        var app3Id = Guid.Parse((await applicationClient.ApplyToEkipAsync(new ApplyToEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            ApplicantId = applicantIds[2].ToString("D"),
            JoinType = (int)EkipComposition.Solo,
            IntroNote = "Applicant 3 requesting join for the last seat."
        })).ApplicationId);

        await applicationClient.ApproveEkipApplicationAsync(new ApproveEkipApplicationGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            ApplicationId = app3Id.ToString("D"),
            HostUserId = hostId.ToString("D")
        });

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var ekip = await db.Set<EkipEntity>().SingleAsync(e => e.Id == ekipId);
            Assert.Equal(totalCapacity, ekip.ApprovedMembersCount);
            Assert.Equal(EkipLifecycleStatus.Full, ekip.LifecycleStatus);
        }

        var app4Id = Guid.Parse((await applicationClient.ApplyToEkipAsync(new ApplyToEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            ApplicantId = applicantIds[3].ToString("D"),
            JoinType = (int)EkipComposition.Solo,
            IntroNote = "Applicant 4 trying to get in."
        })).ApplicationId);

        var capacityException = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await applicationClient.ApproveEkipApplicationAsync(new ApproveEkipApplicationGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                ApplicationId = app4Id.ToString("D"),
                HostUserId = hostId.ToString("D")
            });
        });
        AssertRpcError(capacityException, StatusCode.FailedPrecondition, "APPLICATION.CAPACITY_EXCEEDED");
    }
}