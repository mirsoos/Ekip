using Ekip.Api.Grpc.Ekip;
using Ekip.Api.Grpc.EkipApplication;
using Ekip.Api.Grpc.User;
using Ekip.Domain.Entities.Ekip;
using Ekip.Domain.Entities.EkipApplication;
using Ekip.Domain.Entities.Location;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Enums.EkipApplication;
using Ekip.Domain.Enums.User;
using Ekip.Domain.ValueObjects.Ekip;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ekip.IntegrationTests;

[Collection("IntegrationTests")]
public sealed class EkipPhase2VerticalSliceTests(IntegrationTestWebAppFactory factory)
{
    private async Task<Guid> GetOrCreateTestCityIdAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();

        var existingCityId = await db.Set<City>()
            .Where(c => c.IsActive)
            .Select(c => (Guid?)c.Id)
            .FirstOrDefaultAsync();

        if (existingCityId.HasValue)
            return existingCityId.Value;

        var nowUtc = DateTime.UtcNow;
        var country = Country.Create("ایران", "Iran", "IR", "+98", "IRR", "Asia/Tehran", nowUtc);
        var province = Province.Create(country.Id, "تهران", "Tehran", nowUtc);
        var cityCenter = GeoLocation.Create(35.6892, 51.3890).Value;
        var city = City.Create(country.Id, province.Id, "تهران", "Tehran", cityCenter, nowUtc);

        db.Set<Country>().Add(country);
        db.Set<Province>().Add(province);
        db.Set<City>().Add(city);
        await db.SaveChangesAsync();

        return city.Id;
    }

    [Fact]
    public async Task FullPhase2Flow_CreateEkip_SpatialJitter_HostMembership_Idempotency_And_Quota_ShouldSucceed()
    {
        using var channel = GrpcChannel.ForAddress(
            "http://localhost",
            new GrpcChannelOptions { HttpClient = factory.CreateDefaultClient() });

        var userClient = new UserGrpc.UserGrpcClient(channel);
        var ekipClient = new EkipGrpc.EkipGrpcClient(channel);

        var nowUtc = DateTime.UtcNow;

        var cityId = await GetOrCreateTestCityIdAsync();

        var hostRegisterResponse = await userClient.RegisterUserAsync(new RegisterUserGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Username = "ekip_creator_hero",
            Password = "StrongPassword123!",
            FirstName = "Babak",
            LastName = "Khorramdin",
            UserGender = (int)Gender.Male,
            BirthDate = "1994-06-12",
            Email = "creator@ekip.app"
        });

        var creatorId = Guid.Parse(hostRegisterResponse.UserId);

        var ekipIdempotencyKey = Guid.CreateVersion7().ToString("D");
        const double exactLat = 35.7760;
        const double exactLon = 51.4110;

        var createRequest = new CreateEkipGrpcRequest
        {
            IdempotencyKey = ekipIdempotencyKey,
            CreatorId = creatorId.ToString("D"),
            Title = "Strategic Boardgame Night in Tehran",
            Description = "Join us for an intense strategic boardgame session at Mellat Park!",
            Category = (int)EkipCategory.Entertainment,
            SubCategory = "Boardgames",
            CityId = cityId.ToString("D"),
            LocationName = "Mellat Park Cafe",
            AddressDetail = "Valiasr Ave, Near Mellat Park Main Gate, Cafe 2nd Floor",
            Latitude = exactLat,
            Longitude = exactLon,
            IsDetailsPrivate = true,
            HostComposition = (int)EkipComposition.Solo,
            MinMembers = 2,
            MaxMembers = 6,
            EventDateTimeUtc = nowUtc.AddDays(7).ToString("O"),
            JoinDeadlineUtc = nowUtc.AddDays(5).ToString("O"),
            TargetGender = (int)EkipTargetGender.Any,
            PremiumOnly = false,
            IsAutoAccept = false
        };

        createRequest.AllowedJoinTypes.Add((int)EkipComposition.Solo);
        createRequest.AllowedJoinTypes.Add((int)EkipComposition.Couple);
        createRequest.Tags.AddRange(["boardgames", "strategy", "fun"]);

        var createResponse1 = await ekipClient.CreateEkipAsync(createRequest);
        var ekipId = Guid.Parse(createResponse1.EkipId);

        var createResponse2 = await ekipClient.CreateEkipAsync(createRequest);
        Assert.Equal(createResponse1.EkipId, createResponse2.EkipId);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();

            var ekip = await db.Set<Domain.Entities.Ekip.Ekip>().SingleAsync(e => e.Id == ekipId);
            Assert.Equal(creatorId, ekip.CreatorId);
            Assert.Equal(EkipLifecycleStatus.Published, ekip.LifecycleStatus);
            Assert.Equal(1, ekip.ApprovedMembersCount);
            Assert.True(ekip.IsDetailsPrivate);

            Assert.Equal(exactLat, ekip.ExactLocationPoint.Latitude);
            Assert.Equal(exactLon, ekip.ExactLocationPoint.Longitude);

            Assert.NotEqual(ekip.ExactLocationPoint, ekip.PublicMapPoint);

            var jitterDistanceMeters = ekip.ExactLocationPoint.DistanceInMetersTo(ekip.PublicMapPoint);
            Assert.InRange(jitterDistanceMeters, 290.0, 510.0);

            var hostMember = await db.Set<EkipMember>().SingleAsync(m => m.EkipId == ekipId && m.UserId == creatorId);
            Assert.Equal(EkipRole.Host, hostMember.Role);
            Assert.Equal(EkipMembershipStatus.Active, hostMember.MembershipStatus);
            Assert.Equal(AttendanceStatus.Registered, hostMember.AttendanceStatus);
            Assert.Null(hostMember.ApplicationId);
        }

        var req2 = createRequest.Clone();
        req2.IdempotencyKey = Guid.CreateVersion7().ToString("D");
        req2.Title = "Second Active Ekip";
        await ekipClient.CreateEkipAsync(req2);

        var req3 = createRequest.Clone();
        req3.IdempotencyKey = Guid.CreateVersion7().ToString("D");
        req3.Title = "Third Active Ekip";
        await ekipClient.CreateEkipAsync(req3);

        var req4 = createRequest.Clone();
        req4.IdempotencyKey = Guid.CreateVersion7().ToString("D");
        req4.Title = "Fourth Over-Limit Ekip";

        var quotaException = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await ekipClient.CreateEkipAsync(req4);
        });

        Assert.Equal(StatusCode.FailedPrecondition, quotaException.StatusCode);
        var errorCode = quotaException.Trailers.GetValue("x-error-code");
        Assert.Equal("EKIP.MAX_ACTIVE_LIMIT_REACHED", errorCode);
    }

    [Theory]
    [InlineData("Past Event Date", -1, 5, 2, 6, "EKIP.EVENT_MUST_BE_IN_FUTURE", StatusCode.InvalidArgument)]
    [InlineData("Invalid Join Deadline", 5, 6, 2, 6, "EKIP.INVALID_JOIN_DEADLINE", StatusCode.InvalidArgument)]
    [InlineData("Capacity Below 2", 5, 2, 1, 6, "EKIP.INVALID_MIN_MEMBERS", StatusCode.InvalidArgument)]
    public async Task CreateEkip_WithInvalidBusinessRules_ShouldFailWithStructuredValidationErrors(
        string title,
        int eventDaysOffset,
        int deadlineDaysOffset,
        int minMembers,
        int maxMembers,
        string expectedErrorCode,
        StatusCode expectedStatusCode)
    {
        using var channel = GrpcChannel.ForAddress(
            "http://localhost",
            new GrpcChannelOptions { HttpClient = factory.CreateDefaultClient() });

        var ekipClient = new EkipGrpc.EkipGrpcClient(channel);
        var nowUtc = DateTime.UtcNow;

        var validCityId = await GetOrCreateTestCityIdAsync();

        var request = new CreateEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            CreatorId = Guid.CreateVersion7().ToString("D"),
            Title = title,
            Description = "Testing boundary validation rules in integration tests.",
            Category = (int)EkipCategory.Education,
            SubCategory = "Workshops",
            CityId = validCityId.ToString("D"),
            LocationName = "Test Library",
            AddressDetail = "Main Street, Building 4",
            Latitude = 35.7000,
            Longitude = 51.4000,
            IsDetailsPrivate = false,
            HostComposition = (int)EkipComposition.Solo,
            MinMembers = minMembers,
            MaxMembers = maxMembers,
            EventDateTimeUtc = nowUtc.AddDays(eventDaysOffset).ToString("O"),
            JoinDeadlineUtc = nowUtc.AddDays(deadlineDaysOffset).ToString("O"),
            TargetGender = (int)EkipTargetGender.Any
        };

        request.AllowedJoinTypes.Add((int)EkipComposition.Solo);

        var exception = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await ekipClient.CreateEkipAsync(request);
        });

        Assert.Equal(expectedStatusCode, exception.StatusCode);

        var actualErrorCode = exception.Trailers.GetValue("x-error-code");
        var errorsJson = exception.Trailers.GetValue("x-errors-json");

        var containsExpectedCode = actualErrorCode == expectedErrorCode ||
                                   (errorsJson is not null && errorsJson.Contains(expectedErrorCode));

        Assert.True(
            containsExpectedCode,
            $"Expected error code '{expectedErrorCode}' was not found. actual x-error-code: '{actualErrorCode}', x-errors-json: '{errorsJson}'");
    }

    [Fact]
    public async Task ConcurrentApplications_ForLastRemainingSeats_WithAutoAccept_ShouldStrictlyEnforceCapacityAndPreventOverbooking()
    {
        using var channel = GrpcChannel.ForAddress(
            "http://localhost",
            new GrpcChannelOptions { HttpClient = factory.CreateDefaultClient() });

        var userClient = new UserGrpc.UserGrpcClient(channel);
        var ekipClient = new EkipGrpc.EkipGrpcClient(channel);
        var applicationClient = new EkipApplicationGrpc.EkipApplicationGrpcClient(channel);

        var nowUtc = DateTime.UtcNow;
        var cityId = await GetOrCreateTestCityIdAsync();

        var hostResponse = await userClient.RegisterUserAsync(new RegisterUserGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Username = "host_capacity_hero",
            Password = "StrongPassword123!",
            FirstName = "Sina",
            LastName = "Tehrani",
            UserGender = (int)Gender.Male,
            BirthDate = "1993-04-10",
            Email = "host_capacity@ekip.app"
        });

        var hostId = Guid.Parse(hostResponse.UserId);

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
            TargetGender = (int)EkipTargetGender.Any,
            PremiumOnly = false,
            IsAutoAccept = true
        };

        createEkipRequest.AllowedJoinTypes.Add((int)EkipComposition.Solo);

        var ekipResponse = await ekipClient.CreateEkipAsync(createEkipRequest);
        var ekipId = Guid.Parse(ekipResponse.EkipId);

        const int applicantsCount = 10;
        var applicantRegisterTasks = Enumerable.Range(1, applicantsCount).Select(async index =>
        {
            return await userClient.RegisterUserAsync(new RegisterUserGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                Username = $"applicant_{index}_{Guid.NewGuid():N}"[..20],
                Password = "StrongPassword123!",
                FirstName = $"Applicant{index}",
                LastName = "Gamer",
                UserGender = (int)Gender.Female,
                BirthDate = "1997-08-15",
                Email = $"app_{index}_{Guid.NewGuid():N}"[..25] + "@ekip.app"
            });
        });

        var registeredApplicants = await Task.WhenAll(applicantRegisterTasks);
        var applicantIds = registeredApplicants.Select(r => Guid.Parse(r.UserId)).ToList();

        var applyTasks = applicantIds.Select(async applicantId =>
        {
            return await applicationClient.ApplyToEkipAsync(new ApplyToEkipGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                EkipId = ekipId.ToString("D"),
                ApplicantId = applicantId.ToString("D"),
                JoinType = (int)EkipComposition.Solo,
                IntroNote = "I am a passionate strategic boardgamer ready to join!"
            });
        });

        var applyResponses = await Task.WhenAll(applyTasks);
        Assert.Equal(applicantsCount, applyResponses.Length);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();

            var ekip = await db.Set<Domain.Entities.Ekip.Ekip>().SingleAsync(e => e.Id == ekipId);
            Assert.Equal(totalCapacity, ekip.ApprovedMembersCount);
            Assert.Equal(EkipLifecycleStatus.Full, ekip.LifecycleStatus);

            var members = await db.Set<EkipMember>()
                .Where(m => m.EkipId == ekipId)
                .ToListAsync();

            Assert.Equal(totalCapacity, members.Count);
            Assert.Single(members, m => m.Role == EkipRole.Host && m.UserId == hostId);
            Assert.Equal(2, members.Count(m => m.Role == EkipRole.Participant));

            var applications = await db.Set<EkipApplication>()
                .Where(a => a.EkipId == ekipId)
                .OrderBy(a => a.CreatedAtUtc)
                .ToListAsync();

            Assert.Equal(applicantsCount, applications.Count);

            var approvedCount = applications.Count(a => a.ApplicationStatus == EkipApplicationStatus.Approved);
            var waitlistedCount = applications.Count(a => a.ApplicationStatus == EkipApplicationStatus.Waitlisted);

            Assert.Equal(2, approvedCount);
            Assert.Equal(8, waitlistedCount);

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
}