using Ekip.Api.Grpc.UserRelation;
using Ekip.Application.Features.User.Commands.BlockUser;
using Ekip.Application.Features.User.Commands.RespondFriendRequest;
using Ekip.Application.Features.User.Commands.SendFriendRequest;
using Ekip.Application.Features.User.Commands.UnblockUser;
using Ekip.Application.Features.User.Commands.UnfollowUser;
using Ekip.Application.Features.User.Queries.GetBlockedUsers;
using Ekip.Application.Features.User.Queries.GetPendingFriendRequests;
using Ekip.Application.Features.User.Queries.GetUserFriends;
using Ekip.Domain.Enums.User;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace Ekip.Api.gRPC.Services;

[Authorize]
public sealed class UserRelationGrpcService(ISender sender) : UserRelationGrpc.UserRelationGrpcBase
{
    public override async Task<UserRelationActionGrpcResponse> SendFriendRequest(
        SendFriendRequestGrpcRequest request,
        ServerCallContext context)
    {
        var requesterId = context.GetAuthenticatedUserId();
        var targetId = Guid.TryParse(request.TargetUserId, out var tId) ? tId : Guid.Empty;

        var result = await sender.Send(
            new SendFriendRequestCommand(requesterId, targetId),
            context.CancellationToken);

        result.EnsureSuccess();
        return new UserRelationActionGrpcResponse { Success = true };
    }

    public override async Task<UserRelationActionGrpcResponse> RespondFriendRequest(
        RespondFriendRequestGrpcRequest request,
        ServerCallContext context)
    {
        var actorId = context.GetAuthenticatedUserId();
        var requesterId = Guid.TryParse(request.RequesterId, out var rId) ? rId : Guid.Empty;

        var result = await sender.Send(
            new RespondFriendRequestCommand(actorId, requesterId, request.Accept),
            context.CancellationToken);

        result.EnsureSuccess();
        return new UserRelationActionGrpcResponse { Success = true };
    }

    public override async Task<UserRelationActionGrpcResponse> UnfollowUser(
        UnfollowUserGrpcRequest request,
        ServerCallContext context)
    {
        var actorId = context.GetAuthenticatedUserId();
        var targetId = Guid.TryParse(request.TargetUserId, out var tId) ? tId : Guid.Empty;

        var result = await sender.Send(
            new UnfollowUserCommand(actorId, targetId),
            context.CancellationToken);

        result.EnsureSuccess();
        return new UserRelationActionGrpcResponse { Success = true };
    }

    public override async Task<UserRelationActionGrpcResponse> BlockUser(
        BlockUserGrpcRequest request,
        ServerCallContext context)
    {
        var blockerId = context.GetAuthenticatedUserId();
        var targetId = Guid.TryParse(request.TargetUserId, out var tId) ? tId : Guid.Empty;

        var result = await sender.Send(
            new BlockUserCommand(blockerId, targetId),
            context.CancellationToken);

        result.EnsureSuccess();
        return new UserRelationActionGrpcResponse { Success = true };
    }

    public override async Task<UserRelationActionGrpcResponse> UnblockUser(
        UnblockUserGrpcRequest request,
        ServerCallContext context)
    {
        var actorId = context.GetAuthenticatedUserId();
        var targetId = Guid.TryParse(request.TargetUserId, out var tId) ? tId : Guid.Empty;

        var result = await sender.Send(
            new UnblockUserCommand(actorId, targetId),
            context.CancellationToken);

        result.EnsureSuccess();
        return new UserRelationActionGrpcResponse { Success = true };
    }

    public override async Task<GetUserFriendsGrpcResponse> GetUserFriends(
        GetUserFriendsGrpcRequest request,
        ServerCallContext context)
    {
        var viewerUserId = context.GetAuthenticatedUserId();
        var targetUserId = Guid.TryParse(request.TargetUserId, out var tId) ? tId : Guid.Empty;

        var result = await sender.Send(
            new GetUserFriendsQuery(
                ViewerUserId: viewerUserId,
                TargetUserId: targetUserId,
                Search: request.HasSearch ? request.Search : null,
                Cursor: request.HasCursor ? request.Cursor : null,
                PageSize: request.PageSize > 0 ? request.PageSize : 20),
            context.CancellationToken);

        var paged = result.GetValueOrThrowRpc();

        var response = new GetUserFriendsGrpcResponse();
        if (paged.NextCursor is not null)
            response.NextCursor = paged.NextCursor;

        foreach (var item in paged.Items)
        {
            var grpcItem = new FriendListItemGrpcDto
            {
                RelationId = item.RelationId.ToString("D"),
                UserId = item.UserId.ToString("D"),
                Username = item.Username,
                FirstName = item.FirstName,
                LastName = item.LastName,
                IsFaceVerified = item.IsFaceVerified,
                IsNationalIdVerified = item.IsNationalIdVerified,
                FriendsSinceUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.FriendsSinceUtc, DateTimeKind.Utc))
            };

            if (item.AvatarAssetId.HasValue)
                grpcItem.AvatarAssetId = item.AvatarAssetId.Value.ToString("D");

            response.Items.Add(grpcItem);
        }

        return response;
    }

    public override async Task<GetPendingFriendRequestsGrpcResponse> GetPendingFriendRequests(
        GetPendingFriendRequestsGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();
        var direction = request.Direction == FriendRequestDirectionGrpc.Outgoing
            ? FriendRequestDirection.Outgoing
            : FriendRequestDirection.Incoming;

        var result = await sender.Send(
            new GetPendingFriendRequestsQuery(
                UserId: userId,
                Direction: direction,
                Cursor: request.HasCursor ? request.Cursor : null,
                PageSize: request.PageSize > 0 ? request.PageSize : 20),
            context.CancellationToken);

        var paged = result.GetValueOrThrowRpc();

        var response = new GetPendingFriendRequestsGrpcResponse();
        if (paged.NextCursor is not null)
            response.NextCursor = paged.NextCursor;

        foreach (var item in paged.Items)
        {
            var grpcItem = new FriendRequestItemGrpcDto
            {
                RelationId = item.RelationId.ToString("D"),
                UserId = item.UserId.ToString("D"),
                Username = item.Username,
                FirstName = item.FirstName,
                LastName = item.LastName,
                IsFaceVerified = item.IsFaceVerified,
                IsNationalIdVerified = item.IsNationalIdVerified,
                RequestedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.RequestedAtUtc, DateTimeKind.Utc))
            };

            if (item.AvatarAssetId.HasValue)
                grpcItem.AvatarAssetId = item.AvatarAssetId.Value.ToString("D");

            response.Items.Add(grpcItem);
        }

        return response;
    }

    public override async Task<GetBlockedUsersGrpcResponse> GetBlockedUsers(
        GetBlockedUsersGrpcRequest request,
        ServerCallContext context)
    {
        var blockerUserId = context.GetAuthenticatedUserId();

        var result = await sender.Send(
            new GetBlockedUsersQuery(
                BlockerUserId: blockerUserId,
                Cursor: request.HasCursor ? request.Cursor : null,
                PageSize: request.PageSize > 0 ? request.PageSize : 20),
            context.CancellationToken);

        var paged = result.GetValueOrThrowRpc();

        var response = new GetBlockedUsersGrpcResponse { HasMore = paged.HasMore };
        if (paged.NextCursor is not null)
            response.NextCursor = paged.NextCursor;

        foreach (var item in paged.Items)
        {
            var grpcItem = new BlockedUserItemGrpcDto
            {
                RelationId = item.RelationId.ToString("D"),
                UserId = item.UserId.ToString("D"),
                Username = item.Username,
                FirstName = item.FirstName,
                LastName = item.LastName,
                BlockedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.BlockedAtUtc, DateTimeKind.Utc))
            };

            if (item.AvatarAssetId.HasValue)
                grpcItem.AvatarAssetId = item.AvatarAssetId.Value.ToString("D");

            response.Items.Add(grpcItem);
        }

        return response;
    }
}