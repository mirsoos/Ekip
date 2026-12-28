using Ekip.Api.Grpc.User;
using Ekip.Domain.Entities.Gamification;
using Ekip.Domain.Enums.Gamification;
using Ekip.Domain.Events.Gamification;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using MassTransit;
using MassTransit.EntityFrameworkCoreIntegration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ekip.IntegrationTests.Features.Gamification;

[Collection("IntegrationTests")]
public sealed class ConsumerSerializationRetryTests(IntegrationTestWebAppFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task SerializationFailure_RetriesSameMessage_AndCommitsMissionOnce()
    {
        using var channel = CreateGrpcChannel();
        var client = new UserGrpc.UserGrpcClient(channel);
        var userId = await RegisterTestUserAsync(client, "retry_serialization");
        var suffix = Guid.NewGuid().ToString("N");
        var sequence = $"test_retry_seq_{suffix}";
        var function = $"test_retry_fn_{suffix}";
        var trigger = $"test_retry_trg_{suffix}";
        Guid missionId;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var mission = Mission.Create($"retry_{suffix}", "Retry", "Retry serialization failure",
                MissionRecurrence.OneTime, ReputationEventType.FaceVerified, 2, 1, 0).Value;
            missionId = mission.Id;
            db.Missions.Add(mission);
            await db.SaveChangesAsync();
            await db.Database.ExecuteSqlRawAsync($"CREATE SEQUENCE {sequence}");
            await db.Database.ExecuteSqlRawAsync($"""
                CREATE FUNCTION {function}() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                  IF NEW.user_id = '{userId:D}'::uuid AND NEW.mission_id = '{missionId:D}'::uuid
                     AND nextval('{sequence}') = 1 THEN
                    RAISE EXCEPTION 'injected serialization failure' USING ERRCODE = '40001';
                  END IF;
                  RETURN NEW;
                END $$
                """);
            await db.Database.ExecuteSqlRawAsync($"CREATE TRIGGER {trigger} BEFORE INSERT ON user_mission_progress FOR EACH ROW EXECUTE FUNCTION {function}()");
        }
        try
        {
            var messageId = Guid.NewGuid();
            var bus = Factory.Services.GetRequiredService<IBus>();
            var endpoint = await bus.GetSendEndpoint(new Uri("queue:reputation-event-applied-progress"));
            var message = new ReputationEventAppliedDomainEvent(userId, ReputationEventType.FaceVerified, 1, 1, DateTime.UtcNow);
            await endpoint.Send(message, ctx => ctx.MessageId = messageId);
            var committed = await WaitUntilAsync(async () =>
            {
                using var scope = Factory.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
                return await db.Set<InboxState>().AsNoTracking().AnyAsync(x => x.MessageId == messageId && x.Delivered != null)
                    && await db.UserMissionProgresses.AsNoTracking().AnyAsync(x => x.UserId == userId && x.MissionId == missionId && x.CurrentCount == 1 && !x.IsCompleted);
            }, TimeSpan.FromSeconds(30));
            if (!committed)
            {
                using var diagnostic = Factory.Services.CreateScope();
                var db = diagnostic.ServiceProvider.GetRequiredService<EkipDbContext>();
                var inbox = await db.Set<InboxState>().AsNoTracking().Where(x => x.MessageId == messageId)
                    .Select(x => new { x.ReceiveCount, x.Consumed, x.Delivered }).ToListAsync();
                var progress = await db.UserMissionProgresses.AsNoTracking().Where(x => x.UserId == userId && x.MissionId == missionId)
                    .Select(x => new { x.CurrentCount, x.TargetCount, x.IsCompleted }).ToListAsync();
                Assert.Fail($"The message did not commit after 40001. Inbox: {System.Text.Json.JsonSerializer.Serialize(inbox)}; progress: {System.Text.Json.JsonSerializer.Serialize(progress)}");
            }
            using var check = Factory.Services.CreateScope();
            var checkDb = check.ServiceProvider.GetRequiredService<EkipDbContext>();
            var attempts = await checkDb.Database.SqlQueryRaw<long>($"SELECT last_value AS \"Value\" FROM {sequence}").SingleAsync();
            Assert.True(attempts >= 2, "The database trigger did not exercise a retry.");
            var beforeReplay = await checkDb.Set<InboxState>().AsNoTracking()
                .Where(x => x.MessageId == messageId).Select(x => x.ReceiveCount).SingleAsync();
            await endpoint.Send(message, ctx => ctx.MessageId = messageId);
            var replaySeen = await WaitUntilAsync(async () =>
            {
                using var scope = Factory.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
                return await db.Set<InboxState>().AsNoTracking().AnyAsync(x => x.MessageId == messageId && x.ReceiveCount > beforeReplay && x.Delivered != null);
            }, TimeSpan.FromSeconds(15));
            Assert.True(replaySeen, "The duplicate delivery was not observed.");
            TestContext.Current.TestOutputHelper!.WriteLine($"Message {messageId:D} delivered after {attempts} INSERT attempts and redelivered with the same ID.");
            Assert.Equal(1, await checkDb.UserMissionProgresses.CountAsync(x => x.UserId == userId && x.MissionId == missionId));
            Assert.Equal(1, await checkDb.UserMissionProgresses.Where(x => x.UserId == userId && x.MissionId == missionId).Select(x => x.CurrentCount).SingleAsync());
        }
        finally
        {
            using var cleanup = Factory.Services.CreateScope();
            var db = cleanup.ServiceProvider.GetRequiredService<EkipDbContext>();
            await db.Database.ExecuteSqlRawAsync($"DROP TRIGGER IF EXISTS {trigger} ON user_mission_progress");
            await db.Database.ExecuteSqlRawAsync($"DROP FUNCTION IF EXISTS {function}()");
            await db.Database.ExecuteSqlRawAsync($"DROP SEQUENCE IF EXISTS {sequence}");
            await db.Missions.Where(x => x.Id == missionId).ExecuteDeleteAsync();
        }
    }
}
