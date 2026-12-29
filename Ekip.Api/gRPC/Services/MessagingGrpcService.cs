using Ekip.Api.Grpc.Messaging;
using Ekip.Application.DTOs.Messaging;
using Ekip.Application.Features.Messaging.Commands.DeleteChatMessage;
using Ekip.Application.Features.Messaging.Commands.EditChatMessage;
using Ekip.Application.Features.Messaging.Commands.MarkAsRead;
using Ekip.Application.Features.Messaging.Commands.SendMessage;
using Ekip.Application.Features.Messaging.Commands.SetConversationTheme;
using Ekip.Application.Features.Messaging.Commands.StartDirectConversation;
using Ekip.Application.Features.Messaging.Queries.GetConversationMessages;
using Ekip.Application.Features.Messaging.Queries.GetConversations;
using Ekip.Application.Features.Messaging.Queries.GetEkipConversation;
using Ekip.Domain.Enums.Messaging;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace Ekip.Api.gRPC.Services;

[Authorize]
public sealed class MessagingGrpcService(ISender sender) : MessagingGrpc.MessagingGrpcBase
{
    public override async Task<StartDirectConversationGrpcResponse> StartDirectConversation(
        StartDirectConversationGrpcRequest request,
        ServerCallContext context)
    {
        var requesterId = context.GetAuthenticatedUserId();

        var command = new StartDirectConversationCommand(
            RequesterId: requesterId,
            TargetUserId: ParseGuid(request.TargetUserId));

        var result = await sender.Send(command, context.CancellationToken);
        var conversationId = result.GetValueOrThrowRpc();

        return new StartDirectConversationGrpcResponse
        {
            ConversationId = conversationId.ToString("D")
        };
    }

    public override async Task<SendMessageGrpcResponse> SendMessage(
        SendMessageGrpcRequest request,
        ServerCallContext context)
    {
        var senderId = context.GetAuthenticatedUserId();

        var command = new SendMessageCommand(
            IdempotencyKey: ParseGuid(request.IdempotencyKey),
            SenderId: senderId,
            ConversationId: ParseGuid(request.ConversationId),
            Type: (ChatMessageType)request.Type,
            ContentText: request.HasContentText ? request.ContentText : null,
            Attachment: MapAttachmentInput(request.Attachment),
            Location: request.Location is { } loc ? new GeoLocationInput(loc.Latitude, loc.Longitude) : null,
            ReferencedEntityId: ParseOptionalGuid(request.HasReferencedEntityId, request.ReferencedEntityId),
            ReplyToMessageId: ParseOptionalGuid(request.HasReplyToMessageId, request.ReplyToMessageId));

        var result = await sender.Send(command, context.CancellationToken);
        var messageId = result.GetValueOrThrowRpc();

        return new SendMessageGrpcResponse
        {
            MessageId = messageId.ToString("D")
        };
    }

    public override async Task<MessagingActionGrpcResponse> MarkAsRead(
        MarkAsReadGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();

        var command = new MarkAsReadCommand(
            UserId: userId,
            ConversationId: ParseGuid(request.ConversationId),
            LastReadMessageId: ParseGuid(request.LastReadMessageId));

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new MessagingActionGrpcResponse { Success = true };
    }

    public override async Task<MessagingActionGrpcResponse> EditChatMessage(
        EditChatMessageGrpcRequest request,
        ServerCallContext context)
    {
        var editorUserId = context.GetAuthenticatedUserId();

        var command = new EditChatMessageCommand(
            EditorUserId: editorUserId,
            MessageId: ParseGuid(request.MessageId),
            NewContentText: request.NewContentText);

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new MessagingActionGrpcResponse { Success = true };
    }

    public override async Task<MessagingActionGrpcResponse> DeleteChatMessage(
        DeleteChatMessageGrpcRequest request,
        ServerCallContext context)
    {
        var actorUserId = context.GetAuthenticatedUserId();

        var command = new DeleteChatMessageCommand(
            ActorUserId: actorUserId,
            MessageId: ParseGuid(request.MessageId));

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new MessagingActionGrpcResponse { Success = true };
    }

    public override async Task<GetConversationsGrpcResponse> GetConversations(
        GetConversationsGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();

        var query = new GetConversationsQuery(
            UserId: userId,
            Cursor: request.HasCursor ? request.Cursor : null,
            PageSize: request.HasPageSize ? request.PageSize : 20);

        var result = await sender.Send(query, context.CancellationToken);
        var paged = result.GetValueOrThrowRpc();

        var response = new GetConversationsGrpcResponse { HasMore = paged.HasMore };
        if (paged.NextCursor is not null)
            response.NextCursor = paged.NextCursor;

        foreach (var item in paged.Items)
            response.Items.Add(MapToConversationGrpcDto(item));

        return response;
    }

    public override async Task<GetConversationMessagesGrpcResponse> GetConversationMessages(
        GetConversationMessagesGrpcRequest request,
        ServerCallContext context)
    {
        var viewerUserId = context.GetAuthenticatedUserId();

        var query = new GetConversationMessagesQuery(
            ConversationId: ParseGuid(request.ConversationId),
            ViewerUserId: viewerUserId,
            Cursor: request.HasCursor ? request.Cursor : null,
            PageSize: request.HasPageSize ? request.PageSize : 30);

        var result = await sender.Send(query, context.CancellationToken);
        var paged = result.GetValueOrThrowRpc();

        var response = new GetConversationMessagesGrpcResponse { HasMore = paged.HasMore };
        if (paged.NextCursor is not null)
            response.NextCursor = paged.NextCursor;

        foreach (var item in paged.Items)
            response.Items.Add(MapToMessageGrpcDto(item));

        return response;
    }

    public override async Task<ConversationListItemGrpcDto> GetEkipConversation(
        GetEkipConversationGrpcRequest request,
        ServerCallContext context)
    {
        var viewerUserId = context.GetAuthenticatedUserId();
        var result = await sender.Send(
            new GetEkipConversationQuery(
                EkipId: ParseGuid(request.EkipId),
                ViewerUserId: viewerUserId),
            context.CancellationToken);

        return MapToConversationGrpcDto(result.GetValueOrThrowRpc());
    }

    private static Guid ParseGuid(string? raw) =>
        Guid.TryParse(raw, out var parsed) ? parsed : Guid.Empty;

    private static Guid? ParseOptionalGuid(bool hasValue, string? raw) =>
        hasValue && !string.IsNullOrWhiteSpace(raw) ? ParseGuid(raw) : null;

    private static ChatAttachmentInput? MapAttachmentInput(ChatAttachmentGrpcInput? input) =>
        input is null
            ? null
            : new ChatAttachmentInput(
                AssetId: ParseGuid(input.AssetId),
                FileName: input.FileName,
                MimeType: input.MimeType,
                FileSizeBytes: input.FileSizeBytes,
                DurationSeconds: input.HasDurationSeconds ? input.DurationSeconds : null,
                Width: input.HasWidth ? input.Width : null,
                Height: input.HasHeight ? input.Height : null);

    private static ConversationListItemGrpcDto MapToConversationGrpcDto(ConversationListItemDto item)
    {
        var dto = new ConversationListItemGrpcDto
        {
            Id = item.Id.ToString("D"),
            ConversationType = (int)item.ConversationType,
            DisplayName = item.DisplayName,
            LastActivityAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.LastActivityAtUtc, DateTimeKind.Utc)),
            UnreadCount = item.UnreadCount,
            IsMuted = item.IsMuted
        };

        if (item.EkipId.HasValue)
            dto.EkipId = item.EkipId.Value.ToString("D");

        if (item.AvatarAssetId.HasValue)
            dto.AvatarAssetId = item.AvatarAssetId.Value.ToString("D");

        if (item.LastMessagePreview is not null)
            dto.LastMessagePreview = item.LastMessagePreview;

        if (item.LastMessageAtUtc.HasValue)
            dto.LastMessageAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.LastMessageAtUtc.Value, DateTimeKind.Utc));

        if (item.ThemeAssetId.HasValue)
            dto.ThemeAssetId = item.ThemeAssetId.Value.ToString("D");

        return dto;
    }

    private static ChatMessageItemGrpcDto MapToMessageGrpcDto(ChatMessageItemDto item)
    {
        var dto = new ChatMessageItemGrpcDto
        {
            Id = item.Id.ToString("D"),
            ConversationId = item.ConversationId.ToString("D"),
            SenderId = item.SenderId.ToString("D"),
            SenderUsername = item.SenderUsername,
            SenderFirstName = item.SenderFirstName,
            SenderLastName = item.SenderLastName,
            Type = (int)item.Type,
            IsEdited = item.IsEdited,
            IsPinned = item.IsPinned,
            IsMine = item.IsMine,
            CreatedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.CreatedAtUtc, DateTimeKind.Utc))
        };

        if (item.SenderAvatarAssetId.HasValue)
            dto.SenderAvatarAssetId = item.SenderAvatarAssetId.Value.ToString("D");

        if (item.ReplyToMessageId.HasValue)
            dto.ReplyToMessageId = item.ReplyToMessageId.Value.ToString("D");

        if (item.ContentText is not null)
            dto.ContentText = item.ContentText;

        if (item.Attachment is { } att)
        {
            var attDto = new ChatAttachmentGrpcDto
            {
                AssetId = att.AssetId.ToString("D"),
                FileName = att.FileName,
                MimeType = att.MimeType,
                FileSizeBytes = att.FileSizeBytes
            };
            if (att.DurationSeconds.HasValue) attDto.DurationSeconds = att.DurationSeconds.Value;
            if (att.Width.HasValue) attDto.Width = att.Width.Value;
            if (att.Height.HasValue) attDto.Height = att.Height.Value;
            dto.Attachment = attDto;
        }

        if (item.Latitude.HasValue)
            dto.Latitude = item.Latitude.Value;

        if (item.Longitude.HasValue)
            dto.Longitude = item.Longitude.Value;

        if (item.ReferencedEntityId.HasValue)
            dto.ReferencedEntityId = item.ReferencedEntityId.Value.ToString("D");

        return dto;
    }

    public override async Task<MessagingActionGrpcResponse> SetConversationTheme(
        SetConversationThemeGrpcRequest request,
        ServerCallContext context)
    {
        var result = await sender.Send(
            new SetConversationThemeCommand(
                ConversationId: ParseGuid(request.ConversationId),
                ActorUserId: context.GetAuthenticatedUserId(),
                ThemeAssetId: ParseOptionalGuid(request.HasThemeAssetId, request.ThemeAssetId),
                ClearTheme: request.ClearTheme),
            context.CancellationToken);

        result.EnsureSuccess();
        return new MessagingActionGrpcResponse { Success = true };
    }
}