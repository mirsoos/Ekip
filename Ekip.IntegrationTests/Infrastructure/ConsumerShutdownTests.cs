using Ekip.Api.Grpc.User;
using Ekip.Domain.Entities.Gamification;
using Ekip.Domain.Enums.Gamification;
using Ekip.Domain.Events.Gamification;
using Ekip.Persistence.Context;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Ekip.IntegrationTests.Infrastructure;

// The main collection disables parallelization. This test owns its host so
// closing it cannot interrupt a different test or leave a competing consumer.
[CollectionDefinition("Shutdown", DisableParallelization = true)]
public sealed class ShutdownCollection;

[Collection("Shutdown")]
public sealed class ConsumerShutdownTests
{
    [Fact]
    public async Task Shutdown_WithBlockedConsumer_CommitsBeforeDisposingServices()
    {
        await using var factory = new IntegrationTestWebAppFactory();
        await factory.InitializeAsync();
        await new Scenario(factory).RunAsync();
    }

    private sealed class Scenario(IntegrationTestWebAppFactory factory) : IntegrationTestBase(factory)
    {
        public async Task RunAsync()
        {
            using var channel = CreateGrpcChannel();
            var user = await RegisterTestUserAsync(new UserGrpc.UserGrpcClient(channel), "drain");
            var mission = Mission.Create($"shutdown_{Guid.NewGuid():N}", "Shutdown", "Drain",
                MissionRecurrence.OneTime, ReputationEventType.FaceVerified, 2, 1, 0).Value;
            using (var scope = Factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
                db.Add(mission);
                await db.SaveChangesAsync();
            }

            using var targets = IntegrationTestTargets.FromEnvironment();
            await using var connection = new NpgsqlConnection(targets.Postgres);
            await connection.OpenAsync();
            try
            {
                await using var transaction = await connection.BeginTransactionAsync();
                await using var gate = new NpgsqlCommand("LOCK TABLE user_mission_progress IN ACCESS EXCLUSIVE MODE", connection, transaction);
                await gate.ExecuteNonQueryAsync();
                var endpoint = await Factory.Services.GetRequiredService<IBus>()
                    .GetSendEndpoint(new Uri("queue:reputation-event-applied-progress"));
                var id = Guid.NewGuid();
                await endpoint.Send(new ReputationEventAppliedDomainEvent(user, ReputationEventType.FaceVerified,
                    1, 1, DateTime.UtcNow), ctx => ctx.MessageId = id);
                await using var blocked = new NpgsqlCommand("""
                    SELECT EXISTS (SELECT FROM inbox_state WHERE message_id = $1 AND delivered IS NULL)
                        AND EXISTS (SELECT FROM pg_locks WHERE relation = 'user_mission_progress'::regclass AND NOT granted)
                    """, connection, transaction);
                blocked.Parameters.AddWithValue(id);
                Assert.True(await WaitUntilAsync(async () => (bool)(await blocked.ExecuteScalarAsync())!,
                    TimeSpan.FromSeconds(15)), "Consumer never reached the locked table.");

                var shutdown = Factory.DisposeAsync().AsTask();
                Assert.False(shutdown.IsCompleted);
                await transaction.CommitAsync();
                await shutdown;

                await using var committed = new NpgsqlCommand("""
                    SELECT EXISTS (SELECT FROM inbox_state WHERE message_id = $1 AND consumed IS NOT NULL AND delivered IS NOT NULL)
                        AND (SELECT current_count FROM user_mission_progress WHERE user_id = $2 AND mission_id = $3) = 1
                    """, connection);
                committed.Parameters.AddWithValue(id);
                committed.Parameters.AddWithValue(user);
                committed.Parameters.AddWithValue(mission.Id);
                Assert.True((bool)(await committed.ExecuteScalarAsync())!);
            }
            finally
            {
                await using var remove = new NpgsqlCommand("DELETE FROM mission WHERE id = $1", connection);
                remove.Parameters.AddWithValue(mission.Id);
                await remove.ExecuteNonQueryAsync();
            }
        }
    }
}
