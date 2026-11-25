using Ekip.Api.Grpc.Ekip;
using Ekip.Api.Grpc.User;
using Ekip.Application.Interfaces;
using Ekip.Domain.Entities.AI;
using Ekip.Domain.Entities.Ekip;
using Ekip.Domain.Enums.Ekip;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using EkipEntity = Ekip.Domain.Entities.Ekip.Ekip;

namespace Ekip.IntegrationTests.Features.Ekip;

[Collection("IntegrationTests")]
public sealed class RecurringEkipAndVectorTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task EkipLifecycle_ShouldGeneratePgVectorOnCreate_And_SpawnNextRecurringOccurrenceOnComplete_UntilMaxOccurrences()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var ekipClient = new EkipGrpc.EkipGrpcClient(channel);

        var nowUtc = DateTime.UtcNow;
        var cityId = await GetOrCreateTestCityIdAsync();
        var (hostId, hostToken) = await RegisterAndLoginTestUserAsync(userClient, "rec_host");

        var initialEventDate = nowUtc.AddDays(3);
        var createRequest = new CreateEkipGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Title = "Weekly Running Club",
            Description = "Automated weekly running meetup testing pgvector and recurrence.",
            Category = (int)EkipCategory.Entertainment,
            SubCategory = "Running",
            CityId = cityId.ToString("D"),
            LocationName = "Park Entrance",
            AddressDetail = "North Gate, Main Boulevard",
            Latitude = 35.7500,
            Longitude = 51.4100,
            IsDetailsPrivate = false,
            HostComposition = (int)EkipComposition.Solo,
            MinMembers = 2,
            MaxMembers = 10,
            EventDateTimeUtc = initialEventDate.ToString("O"),
            JoinDeadlineUtc = initialEventDate.AddHours(-12).ToString("O"),
            DurationHours = 1.5,
            TargetGender = (int)EkipTargetGender.Any,
            IsAutoAccept = true
        };
        createRequest.AllowedJoinTypes.Add((int)EkipComposition.Solo);

        var firstEkipId = Guid.Parse((await ekipClient.CreateEkipAsync(createRequest, headers: AuthHeaders(hostToken))).EkipId);
        var vectorCreated = await WaitUntilAsync(async () =>
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            return await db.Set<EkipSemanticVector>().AnyAsync(v => v.EkipId == firstEkipId && v.IsAvailable);
        }, TimeSpan.FromSeconds(15));

        Assert.True(vectorCreated, "Timed out waiting for EkipSemanticVector to be created in pgvector.");

        Guid recurringId;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var firstEkip = await db.Set<EkipEntity>().SingleAsync(e => e.Id == firstEkipId);

            var recurringResult = RecurringEkip.Create(
                creatorId: hostId,
                sourceEkipId: firstEkipId,
                frequency: RecurrenceFrequency.Weekly,
                joinDeadlineOffsetHours: 12,
                initialEventDateTimeUtc: firstEkip.EventDateTimeUtc,
                utcNow: DateTime.UtcNow,
                maxOccurrences: 2);

            Assert.True(recurringResult.IsSuccess);
            recurringId = recurringResult.Value.Id;

            db.Set<RecurringEkip>().Add(recurringResult.Value);
            Assert.True(firstEkip.AttachRecurringPattern(recurringId, DateTime.UtcNow).IsSuccess);
            await uow.SaveChangesAsync();
        }

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var firstEkip = await db.Set<EkipEntity>().SingleAsync(e => e.Id == firstEkipId);
            Assert.True(firstEkip.Complete(DateTime.UtcNow).IsSuccess);
            await uow.SaveChangesAsync();
        }

        Guid secondEkipId = Guid.Empty;
        var secondOccurrenceSpawned = await WaitUntilAsync(async () =>
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();

            var spawned = await db.Set<EkipEntity>()
                .FirstOrDefaultAsync(e => e.RecurringEkipId == recurringId && e.Id != firstEkipId);

            if (spawned is null)
                return false;

            secondEkipId = spawned.Id;
            return await db.Set<EkipSemanticVector>().AnyAsync(v => v.EkipId == secondEkipId && v.IsAvailable);
        }, TimeSpan.FromSeconds(15));

        Assert.True(secondOccurrenceSpawned, "Timed out waiting for second recurring occurrence and its semantic vector.");

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();

            var firstVector = await db.Set<EkipSemanticVector>().SingleAsync(v => v.EkipId == firstEkipId);
            Assert.False(firstVector.IsAvailable);

            var recurring = await db.Set<RecurringEkip>().SingleAsync(r => r.Id == recurringId);
            Assert.Equal(2, recurring.OccurrencesCount);
            Assert.False(recurring.IsActive);

            var secondEkip = await db.Set<EkipEntity>().SingleAsync(e => e.Id == secondEkipId);
            Assert.Equal("Weekly Running Club", secondEkip.Title);
            Assert.True(await db.Set<EkipMember>().AnyAsync(m => m.EkipId == secondEkipId && m.UserId == hostId && m.Role == EkipRole.Host));
        }

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var secondEkip = await db.Set<EkipEntity>().SingleAsync(e => e.Id == secondEkipId);
            Assert.True(secondEkip.Complete(DateTime.UtcNow).IsSuccess);
            await uow.SaveChangesAsync();
        }

        var secondVectorDisabled = await WaitUntilAsync(async () =>
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var v2 = await db.Set<EkipSemanticVector>().SingleAsync(v => v.EkipId == secondEkipId);
            return !v2.IsAvailable;
        }, TimeSpan.FromSeconds(15));

        Assert.True(secondVectorDisabled);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var totalChainCount = await db.Set<EkipEntity>().CountAsync(e => e.RecurringEkipId == recurringId);
            Assert.Equal(2, totalChainCount);
        }
    }
}