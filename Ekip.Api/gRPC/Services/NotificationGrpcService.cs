using Ekip.Api.gRPC;
using Ekip.Api.Grpc.Notification;
using Ekip.Application.DTOs.Notification;
using Ekip.Application.Features.Notification.Commands.MarkAllNotificationsAsRead;
using Ekip.Application.Features.Notification.Commands.MarkNotificationAsRead;
using Ekip.Application.Features.Notification.Queries.GetUnreadNotificationsCount;
using Ekip.Application.Features.Notification.Queries.GetUserNotifications;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MediatR;

namespace Ekip.Api.gRPC.Services;

public sealed class NotificationGrpcService(ISender sender) : NotificationGrpc.NotificationGrpcBase
{
    public override async Task<NotificationActionGrpcResponse> MarkNotificationAsRead(
        MarkNotificationAsReadGrpcRequest request,
        ServerCallContext context)
    {
        var command = new MarkNotificationAsReadCommand(
            UserId: ParseGuid(request.UserId),
            NotificationId: ParseGuid(request.NotificationId));

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new NotificationActionGrpcResponse { Success = true };
    }

    public override async Task<MarkAllNotificationsAsReadGrpcResponse> MarkAllNotificationsAsRead(
        MarkAllNotificationsAsReadGrpcRequest request,
        ServerCallContext context)
    {
        var command = new MarkAllNotificationsAsReadCommand(ParseGuid(request.UserId));
        var result = await sender.Send(command, context.CancellationToken);
        var markedCount = result.GetValueOrThrowRpc();

        return new MarkAllNotificationsAsReadGrpcResponse { MarkedCount = markedCount };
    }

    public override async Task<GetUserNotificationsGrpcResponse> GetUserNotifications(
        GetUserNotificationsGrpcRequest request,
        ServerCallContext context)
    {
        var query = new GetUserNotificationsQuery(
            UserId: ParseGuid(request.UserId),
            UnreadOnly: request.UnreadOnly,
            Cursor: request.HasCursor ? request.Cursor : null,
            PageSize: request.HasPageSize ? request.PageSize : 20);

        var result = await sender.Send(query, context.CancellationToken);
        var paged = result.GetValueOrThrowRpc();

        var response = new GetUserNotificationsGrpcResponse { HasMore = paged.HasMore };
        if (paged.NextCursor is not null)
            response.NextCursor = paged.NextCursor;

        foreach (var item in paged.Items)
            response.Items.Add(MapToGrpcDto(item));

        return response;
    }

    public override async Task<GetUnreadNotificationsCountGrpcResponse> GetUnreadNotificationsCount(
        GetUnreadNotificationsCountGrpcRequest request,
        ServerCallContext context)
    {
        var query = new GetUnreadNotificationsCountQuery(ParseGuid(request.UserId));
        var result = await sender.Send(query, context.CancellationToken);
        var unreadCount = result.GetValueOrThrowRpc();

        return new GetUnreadNotificationsCountGrpcResponse { UnreadCount = unreadCount };
    }

    private static Guid ParseGuid(string? raw) =>
        Guid.TryParse(raw, out var parsed) ? parsed : Guid.Empty;

    private static NotificationItemGrpcDto MapToGrpcDto(NotificationItemDto item)
    {
        var dto = new NotificationItemGrpcDto
        {
            Id = item.Id.ToString("D"),
            RecipientId = item.RecipientId.ToString("D"),
            Type = (int)item.Type,
            Title = item.Title,
            Body = item.Body,
            IsRead = item.IsRead,
            CreatedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.CreatedAtUtc, DateTimeKind.Utc))
        };

        if (item.ActorId.HasValue)
            dto.ActorId = item.ActorId.Value.ToString("D");

        if (item.ReferenceEntityId.HasValue)
            dto.ReferenceEntityId = item.ReferenceEntityId.Value.ToString("D");

        if (item.DeepLink is not null)
            dto.DeepLink = item.DeepLink;

        if (item.ReadAtUtc.HasValue)
            dto.ReadAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.ReadAtUtc.Value, DateTimeKind.Utc));

        return dto;
    }
}