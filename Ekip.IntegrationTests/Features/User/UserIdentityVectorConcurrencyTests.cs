using Ekip.Api.Grpc.User;
using Ekip.Domain.Events.User;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using MassTransit;
using MassTransit.EntityFrameworkCoreIntegration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ekip.IntegrationTests.Features.User;

[Collection("IntegrationTests")]
public sealed class UserIdentityVectorConcurrencyTests(IntegrationTestWebAppFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task ConcurrentProfileEvents_CreateOneVector_AndDeliverEveryMessage()
    {
        using var channel = CreateGrpcChannel();
        var client = new UserGrpc.UserGrpcClient(channel);
        var userId = await RegisterTestUserAsync(client, "vector_race");
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            await db.UserProfiles.Where(p => p.UserId == userId)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Bio, "Concurrent identity vector test"));
            await db.UserIdentityVectors.Where(v => v.UserId == userId).ExecuteDeleteAsync();
        }

        var ids = Enumerable.Range(0, 12).Select(_ => Guid.NewGuid()).ToArray();
        // Publish directly to the bus; a scoped IPublishEndpoint uses the bus
        // outbox and requires an explicit DbContext commit.
        var bus = Factory.Services.GetRequiredService<IBus>();
        var endpoint = await bus.GetSendEndpoint(new Uri("queue:user-profile-updated-semantic-vector"));
        await Task.WhenAll(ids.Select(id => endpoint.Send(
            new UserProfileUpdatedDomainEvent(userId, DateTime.UtcNow), ctx => ctx.MessageId = id)));

        var delivered = await WaitUntilAsync(async () =>
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var count = await db.Set<InboxState>().AsNoTracking()
                .CountAsync(x => ids.Contains(x.MessageId) && x.Delivered != null);
            return count == ids.Length;
        }, TimeSpan.FromSeconds(30));
        Assert.True(delivered, "Not all profile event deliveries committed in the inbox.");
        using var checkScope = Factory.Services.CreateScope();
        var checkDb = checkScope.ServiceProvider.GetRequiredService<EkipDbContext>();
        Assert.Equal(1, await checkDb.UserIdentityVectors.CountAsync(v => v.UserId == userId));
    }
}
