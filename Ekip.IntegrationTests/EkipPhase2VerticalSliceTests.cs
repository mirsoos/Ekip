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
            DurationHours = 3.0,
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
            Assert.Equal(3.0, ekip.DurationHours);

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
    [InlineData("Past Event Date", -1, 5, 2, 6, 2.0, "EKIP.EVENT_MUST_BE_IN_FUTURE", StatusCode.InvalidArgument)]
    [InlineData("Invalid Join Deadline", 5, 6, 2, 6, 2.0, "EKIP.INVALID_JOIN_DEADLINE", StatusCode.InvalidArgument)]
    [InlineData("Capacity Below 2", 5, 2, 1, 6, 2.0, "EKIP.INVALID_MIN_MEMBERS", StatusCode.InvalidArgument)]
    [InlineData("Invalid Duration Zero", 5, 2, 2, 6, 0.0, "EKIP.INVALID_DURATION_HOURS", StatusCode.InvalidArgument)]
    public async Task CreateEkip_WithInvalidBusinessRules_ShouldFailWithStructuredValidationErrors(
        string title,
        int eventDaysOffset,
        int deadlineDaysOffset,
        int minMembers,
        int maxMembers,
        double durationHours,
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
            DurationHours = durationHours,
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

        // ۱. ساخت میزبان اکیپ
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
            DurationHours = 3.0,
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

    [Fact]
    public async Task HostApprovalAndRejection_WithCapacityLock_AndSecurity_ShouldSucceed()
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
            Username = "host_decision_hero",
            Password = "StrongPassword123!",
            FirstName = "Kourosh",
            LastName = "Bozorg",
            UserGender = (int)Gender.Male,
            BirthDate = "1991-03-21",
            Email = "host_decision@ekip.app"
        });
        var hostId = Guid.Parse(hostResponse.UserId);

        var strangerResponse = await userClient.RegisterUserAsync(new RegisterUserGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Username = "stranger_attacker",
            Password = "StrongPassword123!",
            FirstName = "Nader",
            LastName = "Afshar",
            UserGender = (int)Gender.Male,
            BirthDate = "1995-07-11",
            Email = "stranger@ekip.app"
        });
        var strangerId = Guid.Parse(strangerResponse.UserId);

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

        var applicantRegisterTasks = Enumerable.Range(1, 4).Select(async index =>
        {
            return await userClient.RegisterUserAsync(new RegisterUserGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                Username = $"manual_app_{index}_{Guid.NewGuid():N}"[..20],
                Password = "StrongPassword123!",
                FirstName = $"Candidate{index}",
                LastName = "Gamer",
                UserGender = (int)Gender.Male,
                BirthDate = "1996-02-14",
                Email = $"cand_{index}_{Guid.NewGuid():N}"[..25] + "@ekip.app"
            });
        });
        var registeredApplicants = await Task.WhenAll(applicantRegisterTasks);
        var applicantIds = registeredApplicants.Select(r => Guid.Parse(r.UserId)).ToList();

        var app1Response = await applicationClient.ApplyToEkipAsync(new ApplyToEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            ApplicantId = applicantIds[0].ToString("D"),
            JoinType = (int)EkipComposition.Solo,
            IntroNote = "Applicant 1 requesting join."
        });
        var app1Id = Guid.Parse(app1Response.ApplicationId);

        var app2Response = await applicationClient.ApplyToEkipAsync(new ApplyToEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            ApplicantId = applicantIds[1].ToString("D"),
            JoinType = (int)EkipComposition.Solo,
            IntroNote = "Applicant 2 requesting join."
        });
        var app2Id = Guid.Parse(app2Response.ApplicationId);

        var securityException = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await applicationClient.ApproveEkipApplicationAsync(new ApproveEkipApplicationGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                ApplicationId = app1Id.ToString("D"),
                HostUserId = strangerId.ToString("D")
            });
        });
        Assert.Equal(StatusCode.PermissionDenied, securityException.StatusCode);
        Assert.Equal("APPLICATION.UNAUTHORIZED_HOST_ACTION", securityException.Trailers.GetValue("x-error-code"));

        var rejectResponse = await applicationClient.RejectEkipApplicationAsync(new RejectEkipApplicationGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            ApplicationId = app1Id.ToString("D"),
            HostUserId = hostId.ToString("D"),
            Reason = "Profile details did not match our playstyle."
        });
        Assert.True(rejectResponse.Success);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var rejectedApp = await db.Set<EkipApplication>().SingleAsync(a => a.Id == app1Id);
            Assert.Equal(EkipApplicationStatus.Rejected, rejectedApp.ApplicationStatus);

            var memberExists = await db.Set<EkipMember>().AnyAsync(m => m.EkipId == ekipId && m.UserId == applicantIds[0]);
            Assert.False(memberExists);
        }

        var approveResponse = await applicationClient.ApproveEkipApplicationAsync(new ApproveEkipApplicationGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            ApplicationId = app2Id.ToString("D"),
            HostUserId = hostId.ToString("D")
        });
        Assert.True(approveResponse.Success);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();

            var approvedApp = await db.Set<EkipApplication>().SingleAsync(a => a.Id == app2Id);
            Assert.Equal(EkipApplicationStatus.Approved, approvedApp.ApplicationStatus);

            var ekip = await db.Set<Domain.Entities.Ekip.Ekip>().SingleAsync(e => e.Id == ekipId);
            Assert.Equal(2, ekip.ApprovedMembersCount);
            Assert.Equal(EkipLifecycleStatus.Published, ekip.LifecycleStatus);

            var member = await db.Set<EkipMember>().SingleAsync(m => m.EkipId == ekipId && m.UserId == applicantIds[1]);
            Assert.Equal(EkipRole.Participant, member.Role);
            Assert.Equal(EkipMembershipStatus.Active, member.MembershipStatus);
            Assert.Equal(app2Id, member.ApplicationId);
        }

        var app3Response = await applicationClient.ApplyToEkipAsync(new ApplyToEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            ApplicantId = applicantIds[2].ToString("D"),
            JoinType = (int)EkipComposition.Solo,
            IntroNote = "Applicant 3 requesting join for the last seat."
        });
        var app3Id = Guid.Parse(app3Response.ApplicationId);

        await applicationClient.ApproveEkipApplicationAsync(new ApproveEkipApplicationGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            ApplicationId = app3Id.ToString("D"),
            HostUserId = hostId.ToString("D")
        });

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var ekip = await db.Set<Domain.Entities.Ekip.Ekip>().SingleAsync(e => e.Id == ekipId);
            Assert.Equal(totalCapacity, ekip.ApprovedMembersCount);
            Assert.Equal(EkipLifecycleStatus.Full, ekip.LifecycleStatus);
        }

        var app4Response = await applicationClient.ApplyToEkipAsync(new ApplyToEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            ApplicantId = applicantIds[3].ToString("D"),
            JoinType = (int)EkipComposition.Solo,
            IntroNote = "Applicant 4 trying to get in."
        });
        var app4Id = Guid.Parse(app4Response.ApplicationId);

        var capacityException = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await applicationClient.ApproveEkipApplicationAsync(new ApproveEkipApplicationGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                ApplicationId = app4Id.ToString("D"),
                HostUserId = hostId.ToString("D")
            });
        });
        Assert.Equal(StatusCode.FailedPrecondition, capacityException.StatusCode);
        Assert.Equal("APPLICATION.CAPACITY_EXCEEDED", capacityException.Trailers.GetValue("x-error-code"));
    }

    [Fact]
    public async Task MemberGpsCheckIn_WithinRadiusAndTimeWindow_ShouldSucceed_AndRejectWhenOutOfRangeOrTime()
    {
        using var channel = GrpcChannel.ForAddress(
            "http://localhost",
            new GrpcChannelOptions { HttpClient = factory.CreateDefaultClient() });

        var userClient = new UserGrpc.UserGrpcClient(channel);
        var ekipClient = new EkipGrpc.EkipGrpcClient(channel);
        var nowUtc = DateTime.UtcNow;
        var cityId = await GetOrCreateTestCityIdAsync();

        var hostResponse = await userClient.RegisterUserAsync(new RegisterUserGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Username = "checkin_host_" + Guid.NewGuid().ToString("N")[..8],
            Password = "StrongPassword123!",
            FirstName = "Ali",
            LastName = "Checkini",
            UserGender = (int)Gender.Male,
            BirthDate = "1992-05-10",
            Email = "host_" + Guid.NewGuid().ToString("N")[..8] + "@ekip.app"
        });
        var hostId = Guid.Parse(hostResponse.UserId);

        const double exactLat = 35.7760;
        const double exactLon = 51.4110;
        var createRequest = new CreateEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            CreatorId = hostId.ToString("D"),
            Title = "GPS CheckIn Verification Meetup",
            Description = "Testing physical presence check-in with GPS and time windows.",
            Category = (int)EkipCategory.Entertainment,
            SubCategory = "Sports",
            CityId = cityId.ToString("D"),
            LocationName = "Mellat Park Track",
            AddressDetail = "Near Central Lake",
            Latitude = exactLat,
            Longitude = exactLon,
            IsDetailsPrivate = false,
            HostComposition = (int)EkipComposition.Solo,
            MinMembers = 2,
            MaxMembers = 5,
            EventDateTimeUtc = nowUtc.AddDays(2).ToString("O"),
            JoinDeadlineUtc = nowUtc.AddDays(1).ToString("O"),
            DurationHours = 2.0,
            TargetGender = (int)EkipTargetGender.Any,
            PremiumOnly = false,
            IsAutoAccept = false
        };
        createRequest.AllowedJoinTypes.Add((int)EkipComposition.Solo);

        var ekipResponse = await ekipClient.CreateEkipAsync(createRequest);
        var ekipId = Guid.Parse(ekipResponse.EkipId);

        var prematureException = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await ekipClient.CheckInMemberAsync(new CheckInMemberGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                EkipId = ekipId.ToString("D"),
                UserId = hostId.ToString("D"),
                Latitude = exactLat,
                Longitude = exactLon
            });
        });
        Assert.Equal(StatusCode.InvalidArgument, prematureException.StatusCode);
        Assert.Equal("EKIP.CHECK_IN_TIME_WINDOW_INVALID", prematureException.Trailers.GetValue("x-error-code"));

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE ekip SET event_date_time_utc = {nowUtc.AddHours(-1)} WHERE id = {ekipId}");
        }

        const double outOfRangeLat = 35.7950;
        const double outOfRangeLon = 51.4350;
        var outOfRangeException = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await ekipClient.CheckInMemberAsync(new CheckInMemberGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                EkipId = ekipId.ToString("D"),
                UserId = hostId.ToString("D"),
                Latitude = outOfRangeLat,
                Longitude = outOfRangeLon
            });
        });
        Assert.Equal(StatusCode.InvalidArgument, outOfRangeException.StatusCode);
        Assert.Equal("EKIP.CHECK_IN_LOCATION_OUT_OF_RANGE", outOfRangeException.Trailers.GetValue("x-error-code"));

        const double nearbyLat = 35.7763;
        const double nearbyLon = 51.4113;
        var checkInResponse = await ekipClient.CheckInMemberAsync(new CheckInMemberGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            EkipId = ekipId.ToString("D"),
            UserId = hostId.ToString("D"),
            Latitude = nearbyLat,
            Longitude = nearbyLon
        });
        Assert.True(checkInResponse.Success);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var hostMember = await db.Set<EkipMember>().SingleAsync(m => m.EkipId == ekipId && m.UserId == hostId);
            Assert.Equal(AttendanceStatus.CheckedIn, hostMember.AttendanceStatus);
            Assert.NotNull(hostMember.CheckInAtUtc);
            Assert.NotNull(hostMember.CheckInLocation);
            Assert.Equal(Math.Round(nearbyLat, 6), hostMember.CheckInLocation.Latitude);
            Assert.Equal(Math.Round(nearbyLon, 6), hostMember.CheckInLocation.Longitude);
        }

        var duplicateException = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await ekipClient.CheckInMemberAsync(new CheckInMemberGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                EkipId = ekipId.ToString("D"),
                UserId = hostId.ToString("D"),
                Latitude = nearbyLat,
                Longitude = nearbyLon
            });
        });
        Assert.Equal(StatusCode.FailedPrecondition, duplicateException.StatusCode);
        Assert.Equal("EKIP.MEMBER_ALREADY_CHECKED_IN", duplicateException.Trailers.GetValue("x-error-code"));
    }
}