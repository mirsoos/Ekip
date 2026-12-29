using Ekip.Api.Grpc.User;
using Ekip.Api.Grpc.UserRelation;
using Ekip.Application.Caching;
using Ekip.Application.Interfaces;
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

    [Fact]
    public async Task GetUserProfile_ViewerRelationStatus_And_BlockedByTarget_ShouldEnforceAccess()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var relationClient = new UserRelationGrpc.UserRelationGrpcClient(channel);

        var (userA, tokenA) = await RegisterAndLoginTestUserAsync(userClient, "vrel_a");
        var (userB, tokenB) = await RegisterAndLoginTestUserAsync(userClient, "vrel_b");

        var selfProfile = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = userA.ToString("D") },
            headers: AuthHeaders(tokenA));
        Assert.Equal(ViewerRelationStatusGrpc.Self, selfProfile.ViewerRelationStatus);

        var noneProfile = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = userB.ToString("D") },
            headers: AuthHeaders(tokenA));
        Assert.Equal(ViewerRelationStatusGrpc.None, noneProfile.ViewerRelationStatus);

        await relationClient.SendFriendRequestAsync(
            new SendFriendRequestGrpcRequest { TargetUserId = userB.ToString("D") },
            headers: AuthHeaders(tokenA));

        var outgoingProfile = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = userB.ToString("D") },
            headers: AuthHeaders(tokenA));
        Assert.Equal(ViewerRelationStatusGrpc.PendingOutgoing, outgoingProfile.ViewerRelationStatus);

        var incomingProfile = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = userA.ToString("D") },
            headers: AuthHeaders(tokenB));
        Assert.Equal(ViewerRelationStatusGrpc.PendingIncoming, incomingProfile.ViewerRelationStatus);

        await relationClient.RespondFriendRequestAsync(
            new RespondFriendRequestGrpcRequest { RequesterId = userA.ToString("D"), Accept = true },
            headers: AuthHeaders(tokenB));

        var friendsProfile = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = userB.ToString("D") },
            headers: AuthHeaders(tokenA));
        Assert.Equal(ViewerRelationStatusGrpc.Friends, friendsProfile.ViewerRelationStatus);

        await relationClient.BlockUserAsync(
            new BlockUserGrpcRequest { TargetUserId = userB.ToString("D") },
            headers: AuthHeaders(tokenA));

        var blockedByMeProfile = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = userB.ToString("D") },
            headers: AuthHeaders(tokenA));
        Assert.Equal(ViewerRelationStatusGrpc.BlockedByMe, blockedByMeProfile.ViewerRelationStatus);

        var blockedByTargetEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.GetUserProfileAsync(
                new GetUserProfileGrpcRequest { UserId = userA.ToString("D") },
                headers: AuthHeaders(tokenB));
        });
        AssertRpcError(blockedByTargetEx, StatusCode.PermissionDenied, "USER.BLOCKED_BY_USER");
    }

    [Fact]
    public async Task GetUserFriends_And_GetPendingFriendRequests_ShouldPaginate_Filter_And_EnforcePrivacy()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var relationClient = new UserRelationGrpc.UserRelationGrpcClient(channel);

        var (owner, tokenOwner) = await RegisterAndLoginTestUserAsync(userClient, "fr_owner");
        var (friend1, tokenF1) = await RegisterAndLoginTestUserAsync(userClient, "fr_alpha");
        var (friend2, tokenF2) = await RegisterAndLoginTestUserAsync(userClient, "fr_beta");
        var (pendingIn, tokenPin) = await RegisterAndLoginTestUserAsync(userClient, "fr_pin");
        var (pendingOut, tokenPout) = await RegisterAndLoginTestUserAsync(userClient, "fr_pout");
        var (viewer, tokenViewer) = await RegisterAndLoginTestUserAsync(userClient, "fr_viewer");

        await relationClient.SendFriendRequestAsync(
            new SendFriendRequestGrpcRequest { TargetUserId = friend1.ToString("D") },
            headers: AuthHeaders(tokenOwner));
        await relationClient.RespondFriendRequestAsync(
            new RespondFriendRequestGrpcRequest { RequesterId = owner.ToString("D"), Accept = true },
            headers: AuthHeaders(tokenF1));

        await relationClient.SendFriendRequestAsync(
            new SendFriendRequestGrpcRequest { TargetUserId = friend2.ToString("D") },
            headers: AuthHeaders(tokenOwner));
        await relationClient.RespondFriendRequestAsync(
            new RespondFriendRequestGrpcRequest { RequesterId = owner.ToString("D"), Accept = true },
            headers: AuthHeaders(tokenF2));

        await relationClient.SendFriendRequestAsync(
            new SendFriendRequestGrpcRequest { TargetUserId = owner.ToString("D") },
            headers: AuthHeaders(tokenPin));
        await relationClient.SendFriendRequestAsync(
            new SendFriendRequestGrpcRequest { TargetUserId = pendingOut.ToString("D") },
            headers: AuthHeaders(tokenOwner));

        var incomingRes = await relationClient.GetPendingFriendRequestsAsync(
            new GetPendingFriendRequestsGrpcRequest
            {
                Direction = FriendRequestDirectionGrpc.Incoming,
                PageSize = 10
            },
            headers: AuthHeaders(tokenOwner));
        var incomingItem = Assert.Single(incomingRes.Items);
        Assert.Equal(pendingIn.ToString("D"), incomingItem.UserId);

        var outgoingRes = await relationClient.GetPendingFriendRequestsAsync(
            new GetPendingFriendRequestsGrpcRequest
            {
                Direction = FriendRequestDirectionGrpc.Outgoing,
                PageSize = 10
            },
            headers: AuthHeaders(tokenOwner));
        var outgoingItem = Assert.Single(outgoingRes.Items);
        Assert.Equal(pendingOut.ToString("D"), outgoingItem.UserId);

        // Viewer blocks friend1, yet friend1 must still appear in owner's friends list
        await relationClient.BlockUserAsync(
            new BlockUserGrpcRequest { TargetUserId = friend1.ToString("D") },
            headers: AuthHeaders(tokenViewer));

        var page1 = await relationClient.GetUserFriendsAsync(
            new GetUserFriendsGrpcRequest
            {
                TargetUserId = owner.ToString("D"),
                PageSize = 1
            },
            headers: AuthHeaders(tokenViewer));
        Assert.Single(page1.Items);
        Assert.True(page1.HasNextCursor);

        var page2 = await relationClient.GetUserFriendsAsync(
            new GetUserFriendsGrpcRequest
            {
                TargetUserId = owner.ToString("D"),
                Cursor = page1.NextCursor,
                PageSize = 1
            },
            headers: AuthHeaders(tokenViewer));
        Assert.Single(page2.Items);
        Assert.False(page2.HasNextCursor);
        Assert.NotEqual(page1.Items[0].UserId, page2.Items[0].UserId);

        var searchRes = await relationClient.GetUserFriendsAsync(
            new GetUserFriendsGrpcRequest
            {
                TargetUserId = owner.ToString("D"),
                Search = "fr_alpha",
                PageSize = 10
            },
            headers: AuthHeaders(tokenViewer));
        var searchedFriend = Assert.Single(searchRes.Items);
        Assert.Equal(friend1.ToString("D"), searchedFriend.UserId);

        // Hide contacts and verify viewer gets PermissionDenied while owner still succeeds
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            await db.Set<UserProfile>()
                .Where(p => p.UserId == owner)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.ShowContacts, false));

            var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
            await cache.RemoveAsync(RedisSchemaKey.UserProfile(owner));
        }

        var hiddenEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await relationClient.GetUserFriendsAsync(
                new GetUserFriendsGrpcRequest
                {
                    TargetUserId = owner.ToString("D"),
                    PageSize = 10
                },
                headers: AuthHeaders(tokenViewer));
        });
        AssertRpcError(hiddenEx, StatusCode.PermissionDenied, "USER.CONTACTS_HIDDEN");

        var selfFriends = await relationClient.GetUserFriendsAsync(
            new GetUserFriendsGrpcRequest
            {
                TargetUserId = owner.ToString("D"),
                PageSize = 10
            },
            headers: AuthHeaders(tokenOwner));
        Assert.Equal(2, selfFriends.Items.Count);
    }

    [Fact]
    public async Task GetUserFriends_WhenBlockedInEitherDirection_ShouldDenyAccess()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var relationClient = new UserRelationGrpc.UserRelationGrpcClient(channel);

        var (userA, tokenA) = await RegisterAndLoginTestUserAsync(userClient, "blk_fr_a");
        var (userB, tokenB) = await RegisterAndLoginTestUserAsync(userClient, "blk_fr_b");

        await relationClient.BlockUserAsync(
            new BlockUserGrpcRequest { TargetUserId = userB.ToString("D") },
            headers: AuthHeaders(tokenA));

        var blockedByMeEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await relationClient.GetUserFriendsAsync(
                new GetUserFriendsGrpcRequest { TargetUserId = userB.ToString("D"), PageSize = 10 },
                headers: AuthHeaders(tokenA));
        });
        AssertRpcError(blockedByMeEx, StatusCode.PermissionDenied, "USER.TARGET_USER_BLOCKED");

        var blockedByTargetEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await relationClient.GetUserFriendsAsync(
                new GetUserFriendsGrpcRequest { TargetUserId = userA.ToString("D"), PageSize = 10 },
                headers: AuthHeaders(tokenB));
        });
        AssertRpcError(blockedByTargetEx, StatusCode.PermissionDenied, "USER.BLOCKED_BY_USER");

        await relationClient.UnblockUserAsync(
            new UnblockUserGrpcRequest { TargetUserId = userB.ToString("D") },
            headers: AuthHeaders(tokenA));

        var afterUnblockA = await relationClient.GetUserFriendsAsync(
            new GetUserFriendsGrpcRequest { TargetUserId = userB.ToString("D"), PageSize = 10 },
            headers: AuthHeaders(tokenA));
        Assert.Empty(afterUnblockA.Items);

        var afterUnblockB = await relationClient.GetUserFriendsAsync(
            new GetUserFriendsGrpcRequest { TargetUserId = userA.ToString("D"), PageSize = 10 },
            headers: AuthHeaders(tokenB));
        Assert.Empty(afterUnblockB.Items);
    }

    [Fact]
    public async Task GetBlockedUsers_ShouldReturnOnlyUsersBlockedByViewer_And_RemoveAfterUnblock()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var relationClient = new UserRelationGrpc.UserRelationGrpcClient(channel);

        var (userA, tokenA) = await RegisterAndLoginTestUserAsync(userClient, "blk_list_a");
        var (userB, tokenB) = await RegisterAndLoginTestUserAsync(userClient, "blk_list_b");
        var (userC, tokenC) = await RegisterAndLoginTestUserAsync(userClient, "blk_list_c");

        // A blocks B; C blocks A (only B should appear in A's blocked list)
        await relationClient.BlockUserAsync(
            new BlockUserGrpcRequest { TargetUserId = userB.ToString("D") },
            headers: AuthHeaders(tokenA));

        await relationClient.BlockUserAsync(
            new BlockUserGrpcRequest { TargetUserId = userA.ToString("D") },
            headers: AuthHeaders(tokenC));

        var listA = await relationClient.GetBlockedUsersAsync(
            new GetBlockedUsersGrpcRequest { PageSize = 10 },
            headers: AuthHeaders(tokenA));

        var blockedItem = Assert.Single(listA.Items);
        Assert.Equal(userB.ToString("D"), blockedItem.UserId);
        Assert.DoesNotContain(listA.Items, i => i.UserId == userC.ToString("D"));

        // Verify C sees A
        var listC = await relationClient.GetBlockedUsersAsync(
            new GetBlockedUsersGrpcRequest { PageSize = 10 },
            headers: AuthHeaders(tokenC));
        var itemInC = Assert.Single(listC.Items);
        Assert.Equal(userA.ToString("D"), itemInC.UserId);

        // After A unblocks B, A's blocked list is empty
        await relationClient.UnblockUserAsync(
            new UnblockUserGrpcRequest { TargetUserId = userB.ToString("D") },
            headers: AuthHeaders(tokenA));

        var listAAfter = await relationClient.GetBlockedUsersAsync(
            new GetBlockedUsersGrpcRequest { PageSize = 10 },
            headers: AuthHeaders(tokenA));
        Assert.Empty(listAAfter.Items);
    }
}