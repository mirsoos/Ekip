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

        var userA = await RegisterTestUserAsync(userClient, "rel_a");
        var userB = await RegisterTestUserAsync(userClient, "rel_b");

        var badGuidEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await relationClient.SendFriendRequestAsync(new SendFriendRequestGrpcRequest
            {
                RequesterId = userA.ToString("D"),
                TargetUserId = "not-a-valid-guid"
            });
        });
        AssertRpcError(badGuidEx, StatusCode.InvalidArgument, "USER.INVALID_USER_ID");

        var selfEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await relationClient.SendFriendRequestAsync(new SendFriendRequestGrpcRequest
            {
                RequesterId = userA.ToString("D"),
                TargetUserId = userA.ToString("D")
            });
        });
        AssertRpcError(selfEx, StatusCode.InvalidArgument, "USER.SELF_RELATION_NOT_ALLOWED");

        var sendRes = await relationClient.SendFriendRequestAsync(new SendFriendRequestGrpcRequest
        {
            RequesterId = userA.ToString("D"),
            TargetUserId = userB.ToString("D")
        });
        Assert.True(sendRes.Success);

        var dupEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await relationClient.SendFriendRequestAsync(new SendFriendRequestGrpcRequest
            {
                RequesterId = userA.ToString("D"),
                TargetUserId = userB.ToString("D")
            });
        });
        AssertRpcError(dupEx, StatusCode.FailedPrecondition, "USER.RELATION_ALREADY_PENDING");

        var mutualRes = await relationClient.SendFriendRequestAsync(new SendFriendRequestGrpcRequest
        {
            RequesterId = userB.ToString("D"),
            TargetUserId = userA.ToString("D")
        });
        Assert.True(mutualRes.Success);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var relation = await db.Set<UserRelation>()
                .SingleAsync(r => (r.RequesterId == userA && r.ReceiverId == userB) ||
                                  (r.RequesterId == userB && r.ReceiverId == userA));
            Assert.Equal(UserRelationStatus.Accepted, relation.Status);
        }

        await relationClient.UnfollowUserAsync(new UnfollowUserGrpcRequest
        {
            ActorUserId = userB.ToString("D"),
            TargetUserId = userA.ToString("D")
        });

        await relationClient.SendFriendRequestAsync(new SendFriendRequestGrpcRequest
        {
            RequesterId = userB.ToString("D"),
            TargetUserId = userA.ToString("D")
        });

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

        await relationClient.RespondFriendRequestAsync(new RespondFriendRequestGrpcRequest
        {
            ActorUserId = userA.ToString("D"),
            RequesterId = userB.ToString("D"),
            Accept = false
        });

        await relationClient.BlockUserAsync(new BlockUserGrpcRequest
        {
            BlockerId = userA.ToString("D"),
            TargetUserId = userB.ToString("D")
        });

        var blockedSendEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await relationClient.SendFriendRequestAsync(new SendFriendRequestGrpcRequest
            {
                RequesterId = userB.ToString("D"),
                TargetUserId = userA.ToString("D")
            });
        });
        AssertRpcError(blockedSendEx, StatusCode.PermissionDenied, "USER.BLOCKED_BY_USER");

        var unauthorizedUnblockEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await relationClient.UnblockUserAsync(new UnblockUserGrpcRequest
            {
                ActorUserId = userB.ToString("D"),
                TargetUserId = userA.ToString("D")
            });
        });
        AssertRpcError(unauthorizedUnblockEx, StatusCode.PermissionDenied, "USER.UNAUTHORIZED_RELATION_ACTION");

        await relationClient.UnblockUserAsync(new UnblockUserGrpcRequest
        {
            ActorUserId = userA.ToString("D"),
            TargetUserId = userB.ToString("D")
        });

        await relationClient.SendFriendRequestAsync(new SendFriendRequestGrpcRequest
        {
            RequesterId = userB.ToString("D"),
            TargetUserId = userA.ToString("D")
        });

        await relationClient.RespondFriendRequestAsync(new RespondFriendRequestGrpcRequest
        {
            ActorUserId = userA.ToString("D"),
            RequesterId = userB.ToString("D"),
            Accept = true
        });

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

        var userA = await RegisterTestUserAsync(userClient, "race_a");
        var userB = await RegisterTestUserAsync(userClient, "race_b");

        var taskAtoB = Task.Run(async () =>
        {
            try
            {
                await relationClient.SendFriendRequestAsync(new SendFriendRequestGrpcRequest
                {
                    RequesterId = userA.ToString("D"),
                    TargetUserId = userB.ToString("D")
                });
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
                await relationClient.SendFriendRequestAsync(new SendFriendRequestGrpcRequest
                {
                    RequesterId = userB.ToString("D"),
                    TargetUserId = userA.ToString("D")
                });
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