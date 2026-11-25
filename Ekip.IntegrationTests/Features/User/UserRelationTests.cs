using Ekip.Api.Grpc.User;
using Ekip.Api.Grpc.UserRelation;
using Ekip.Domain.Entities.User;
using Ekip.Domain.Enums.User;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ekip.IntegrationTests.Features.User;

[Collection("IntegrationTests")]
public sealed class UserRelationTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task UserRelation_FullLifecycle_SecurityGuards_And_DirectionFlip_ShouldSucceed()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var relationClient = new UserRelationGrpc.UserRelationGrpcClient(channel);

        var (userA, tokenA) = await RegisterAndLoginTestUserAsync(userClient, "rel_a");
        var (userB, tokenB) = await RegisterAndLoginTestUserAsync(userClient, "rel_b");

        var unauthEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await relationClient.SendFriendRequestAsync(new SendFriendRequestGrpcRequest
            {
                TargetUserId = userB.ToString("D")
            });
        });
        Assert.Equal(StatusCode.Unauthenticated, unauthEx.StatusCode);

        var badGuidEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await relationClient.SendFriendRequestAsync(
                new SendFriendRequestGrpcRequest { TargetUserId = "not-a-valid-guid" },
                headers: AuthHeaders(tokenA));
        });
        AssertRpcError(badGuidEx, StatusCode.InvalidArgument, "USER.INVALID_USER_ID");

        var selfEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await relationClient.SendFriendRequestAsync(
                new SendFriendRequestGrpcRequest { TargetUserId = userA.ToString("D") },
                headers: AuthHeaders(tokenA));
        });
        AssertRpcError(selfEx, StatusCode.InvalidArgument, "USER.SELF_RELATION_NOT_ALLOWED");

        var sendRes = await relationClient.SendFriendRequestAsync(
            new SendFriendRequestGrpcRequest { TargetUserId = userB.ToString("D") },
            headers: AuthHeaders(tokenA));
        Assert.True(sendRes.Success);

        var dupEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await relationClient.SendFriendRequestAsync(
                new SendFriendRequestGrpcRequest { TargetUserId = userB.ToString("D") },
                headers: AuthHeaders(tokenA));
        });
        AssertRpcError(dupEx, StatusCode.FailedPrecondition, "USER.RELATION_ALREADY_PENDING");

        var mutualRes = await relationClient.SendFriendRequestAsync(
            new SendFriendRequestGrpcRequest { TargetUserId = userA.ToString("D") },
            headers: AuthHeaders(tokenB));
        Assert.True(mutualRes.Success);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var relation = await db.Set<UserRelation>()
                .SingleAsync(r => (r.RequesterId == userA && r.ReceiverId == userB) ||
                                  (r.RequesterId == userB && r.ReceiverId == userA));
            Assert.Equal(UserRelationStatus.Accepted, relation.Status);
        }

        await relationClient.UnfollowUserAsync(
            new UnfollowUserGrpcRequest { TargetUserId = userA.ToString("D") },
            headers: AuthHeaders(tokenB));

        await relationClient.SendFriendRequestAsync(
            new SendFriendRequestGrpcRequest { TargetUserId = userA.ToString("D") },
            headers: AuthHeaders(tokenB));

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var rows = await db.Set<UserRelation>()
                .Where(r => (r.RequesterId == userA && r.ReceiverId == userB) ||
                            (r.RequesterId == userB && r.ReceiverId == userA))
                .ToListAsync();

            var singleRow = Assert.Single(rows);
            Assert.Equal(userB, singleRow.RequesterId);
            Assert.Equal(userA, singleRow.ReceiverId);
            Assert.Equal(UserRelationStatus.Pending, singleRow.Status);
        }

        await relationClient.RespondFriendRequestAsync(
            new RespondFriendRequestGrpcRequest { RequesterId = userB.ToString("D"), Accept = false },
            headers: AuthHeaders(tokenA));

        await relationClient.BlockUserAsync(
            new BlockUserGrpcRequest { TargetUserId = userB.ToString("D") },
            headers: AuthHeaders(tokenA));

        var blockedSendEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await relationClient.SendFriendRequestAsync(
                new SendFriendRequestGrpcRequest { TargetUserId = userA.ToString("D") },
                headers: AuthHeaders(tokenB));
        });
        AssertRpcError(blockedSendEx, StatusCode.PermissionDenied, "USER.BLOCKED_BY_USER");

        var unauthorizedUnblockEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await relationClient.UnblockUserAsync(
                new UnblockUserGrpcRequest { TargetUserId = userA.ToString("D") },
                headers: AuthHeaders(tokenB));
        });
        AssertRpcError(unauthorizedUnblockEx, StatusCode.PermissionDenied, "USER.UNAUTHORIZED_RELATION_ACTION");

        await relationClient.UnblockUserAsync(
            new UnblockUserGrpcRequest { TargetUserId = userB.ToString("D") },
            headers: AuthHeaders(tokenA));

        await relationClient.SendFriendRequestAsync(
            new SendFriendRequestGrpcRequest { TargetUserId = userA.ToString("D") },
            headers: AuthHeaders(tokenB));

        await relationClient.RespondFriendRequestAsync(
            new RespondFriendRequestGrpcRequest { RequesterId = userB.ToString("D"), Accept = true },
            headers: AuthHeaders(tokenA));

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var relation = await db.Set<UserRelation>()
                .SingleAsync(r => (r.RequesterId == userA && r.ReceiverId == userB) ||
                                  (r.RequesterId == userB && r.ReceiverId == userA));
            Assert.Equal(UserRelationStatus.Accepted, relation.Status);
        }
    }

    [Fact]
    public async Task UserRelation_ConcurrentMutualRequests_ShouldPreventDuplicateRowsViaSymmetricalLock()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var relationClient = new UserRelationGrpc.UserRelationGrpcClient(channel);

        var (userA, tokenA) = await RegisterAndLoginTestUserAsync(userClient, "race_a");
        var (userB, tokenB) = await RegisterAndLoginTestUserAsync(userClient, "race_b");

        var taskAtoB = Task.Run(async () =>
        {
            try
            {
                await relationClient.SendFriendRequestAsync(
                    new SendFriendRequestGrpcRequest { TargetUserId = userB.ToString("D") },
                    headers: AuthHeaders(tokenA));
                return (Success: true, Status: StatusCode.OK);
            }
            catch (RpcException ex)
            {
                return (Success: false, Status: ex.StatusCode);
            }
        });

        var taskBtoA = Task.Run(async () =>
        {
            try
            {
                await relationClient.SendFriendRequestAsync(
                    new SendFriendRequestGrpcRequest { TargetUserId = userA.ToString("D") },
                    headers: AuthHeaders(tokenB));
                return (Success: true, Status: StatusCode.OK);
            }
            catch (RpcException ex)
            {
                return (Success: false, Status: ex.StatusCode);
            }
        });

        var results = await Task.WhenAll(taskAtoB, taskBtoA);

        Assert.Contains(results, r => r.Success);
        Assert.DoesNotContain(results, r => !r.Success && r.Status != StatusCode.FailedPrecondition);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var rows = await db.Set<UserRelation>()
                .Where(r => (r.RequesterId == userA && r.ReceiverId == userB) ||
                            (r.RequesterId == userB && r.ReceiverId == userA))
                .ToListAsync();

            Assert.Single(rows);
        }
    }
}