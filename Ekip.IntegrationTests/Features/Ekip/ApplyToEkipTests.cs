using Ekip.Api.Grpc.Ekip;
using Ekip.Api.Grpc.EkipApplication;
using Ekip.Api.Grpc.User;
using Ekip.Domain.Entities.Ekip;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Enums.EkipApplication;
using Ekip.Domain.Enums.User;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using EkipApplicationEntity = Ekip.Domain.Entities.EkipApplication.EkipApplication;
using EkipEntity = Ekip.Domain.Entities.Ekip.Ekip;

namespace Ekip.IntegrationTests.Features.EkipApplication;

[Collection("IntegrationTests")]
public sealed class ApplyToEkipTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task ConcurrentApplications_ForLastRemainingSeats_WithAutoAccept_ShouldStrictlyEnforceCapacityAndPreventOverbooking()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var ekipClient = new EkipGrpc.EkipGrpcClient(channel);
        var applicationClient = new EkipApplicationGrpc.EkipApplicationGrpcClient(channel);

        var nowUtc = DateTime.UtcNow;
        var cityId = await GetOrCreateTestCityIdAsync();
        var hostId = await RegisterTestUserAsync(userClient, "host_cap");

        const int totalCapacity = 3;
        var createEkipRequest = new CreateEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            CreatorId = hostId.ToString("D"),
            Title = "Limited Capacity Boardgame Session",
            Description = "Only 2 spots available! Highly competitive seats.",
            Category = (int)EkipCategory.Entertainment,
            SubCategory = "Boardgames",
            CityId = cityId.ToString("D"),
            LocationName = "Downtown Cafe",
            AddressDetail = "Enghelab Square, Corner 5th",
            Latitude = 35.7000,
            Longitude = 51.3900,
            IsDetailsPrivate = false,
            HostComposition = (int)EkipComposition.Solo,
            MinMembers = 2,
            MaxMembers = totalCapacity,
            EventDateTimeUtc = nowUtc.AddDays(4).ToString("O"),
            JoinDeadlineUtc = nowUtc.AddDays(2).ToString("O"),
            DurationHours = 3.0,
            TargetGender = (int)EkipTargetGender.Any,
            PremiumOnly = false,
            IsAutoAccept = true
        };
        createEkipRequest.AllowedJoinTypes.Add((int)EkipComposition.Solo);

        var ekipResponse = await ekipClient.CreateEkipAsync(createEkipRequest);
        var ekipId = Guid.Parse(ekipResponse.EkipId);

        const int applicantsCount = 10;
        var applicantTasks = Enumerable.Range(1, applicantsCount)
            .Select(i => RegisterTestUserAsync(userClient, $"app_{i}", Gender.Female, "1997-08-15"));
        var applicantIds = await Task.WhenAll(applicantTasks);

        var applyTasks = applicantIds.Select(applicantId =>
            applicationClient.ApplyToEkipAsync(new ApplyToEkipGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                EkipId = ekipId.ToString("D"),
                ApplicantId = applicantId.ToString("D"),
                JoinType = (int)EkipComposition.Solo,
                IntroNote = "I am a passionate strategic boardgamer ready to join!"
            }).ResponseAsync);

        var applyResponses = await Task.WhenAll(applyTasks);
        Assert.Equal(applicantsCount, applyResponses.Length);

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();

        var ekip = await db.Set<EkipEntity>().SingleAsync(e => e.Id == ekipId);
        Assert.Equal(totalCapacity, ekip.ApprovedMembersCount);
        Assert.Equal(EkipLifecycleStatus.Full, ekip.LifecycleStatus);

        var members = await db.Set<EkipMember>()
            .Where(m => m.EkipId == ekipId)
            .ToListAsync();

        Assert.Equal(totalCapacity, members.Count);
        Assert.Single(members, m => m.Role == EkipRole.Host && m.UserId == hostId);
        Assert.Equal(2, members.Count(m => m.Role == EkipRole.Participant));

        var applications = await db.Set<EkipApplicationEntity>()
            .Where(a => a.EkipId == ekipId)
            .OrderBy(a => a.CreatedAtUtc)
            .ToListAsync();

        Assert.Equal(applicantsCount, applications.Count);
        Assert.Equal(2, applications.Count(a => a.ApplicationStatus == EkipApplicationStatus.Approved));
        Assert.Equal(8, applications.Count(a => a.ApplicationStatus == EkipApplicationStatus.Waitlisted));

        var approvedApplicantIds = applications
            .Where(a => a.ApplicationStatus == EkipApplicationStatus.Approved)
            .Select(a => a.ApplicantId)
            .ToHashSet();

        var participantMemberUserIds = members
            .Where(m => m.Role == EkipRole.Participant)
            .Select(m => m.UserId)
            .ToHashSet();

        Assert.Equal(approvedApplicantIds, participantMemberUserIds);
    }
}