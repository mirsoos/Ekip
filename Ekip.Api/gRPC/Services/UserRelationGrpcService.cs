using Ekip.Api.Grpc.UserRelation;
using Ekip.Application.Features.User.Commands.BlockUser;
using Ekip.Application.Features.User.Commands.RespondFriendRequest;
using Ekip.Application.Features.User.Commands.SendFriendRequest;
using Ekip.Application.Features.User.Commands.UnblockUser;
using Ekip.Application.Features.User.Commands.UnfollowUser;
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
}