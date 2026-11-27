using Ekip.Api.Grpc.Ai;
using Ekip.Application.Features.AI.Commands.DeleteAiConversation;
using Ekip.Application.Features.AI.Commands.RenameAiConversation;
using Ekip.Application.Features.AI.Commands.SendAiMessage;
using Ekip.Application.Features.AI.Commands.StartAiConversation;
using Ekip.Application.Features.AI.Queries.GetAiConversationMessages;
using Ekip.Application.Features.AI.Queries.GetAiQuotaStatus;
using Ekip.Application.Features.AI.Queries.GetUserAiConversations;
using Ekip.Domain.Enums.AI;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace Ekip.Api.gRPC.Services;

[Authorize]
public sealed class AiGrpcService(ISender sender) : AiGrpc.AiGrpcBase
{
    public override async Task<StartAiConversationGrpcResponse> StartAiConversation(
        StartAiConversationGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();

        var command = new StartAiConversationCommand(
            UserId: userId,
            ContextMode: (AIContextMode)request.ContextMode,
            Title: request.HasTitle ? request.Title : null);

        var result = await sender.Send(command, context.CancellationToken);
        var conversationId = result.GetValueOrThrowRpc();

        return new StartAiConversationGrpcResponse
        {
            ConversationId = conversationId.ToString("D")
        };
    }

    public override async Task<AiActionGrpcResponse> RenameAiConversation(
        RenameAiConversationGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();

        var command = new RenameAiConversationCommand(
            UserId: userId,
            ConversationId: ParseGuid(request.ConversationId),
            Title: request.Title);

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new AiActionGrpcResponse { Success = true };
    }

    public override async Task<AiActionGrpcResponse> DeleteAiConversation(
        DeleteAiConversationGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();

        var command = new DeleteAiConversationCommand(
            UserId: userId,
            ConversationId: ParseGuid(request.ConversationId));

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new AiActionGrpcResponse { Success = true };
    }

    public override async Task<SendAiMessageGrpcResponse> SendAiMessage(
        SendAiMessageGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();

        var command = new SendAiMessageCommand(
            UserId: userId,
            ConversationId: ParseGuid(request.ConversationId),
            IdempotencyKey: ParseGuid(request.IdempotencyKey),
            Content: request.Content);

        var result = await sender.Send(command, context.CancellationToken);
        var dto = result.GetValueOrThrowRpc();

        var response = new SendAiMessageGrpcResponse
        {
            ConversationId = dto.ConversationId.ToString("D"),
            UserMessageId = dto.UserMessageId.ToString("D"),
            AssistantMessageId = dto.AssistantMessageId.ToString("D"),
            ReplyContent = dto.ReplyContent,
            TokensUsed = dto.TokensUsed,
            RemainingDailyQuota = dto.RemainingDailyQuota,
            CreatedAtUtc = ToUtcTimestamp(dto.CreatedAtUtc)
        };

        foreach (var ekipId in dto.SuggestedEkipIds)
            response.SuggestedEkipIds.Add(ekipId.ToString("D"));

        return response;
    }

    public override async Task<GetUserAiConversationsGrpcResponse> GetUserAiConversations(
        GetUserAiConversationsGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();

        var query = new GetUserAiConversationsQuery(
            UserId: userId,
            Cursor: request.HasCursor ? request.Cursor : null,
            PageSize: request.HasPageSize ? request.PageSize : 20);

        var result = await sender.Send(query, context.CancellationToken);
        var paged = result.GetValueOrThrowRpc();

        var response = new GetUserAiConversationsGrpcResponse
        {
            HasMore = paged.HasMore
        };

        if (paged.NextCursor is not null)
            response.NextCursor = paged.NextCursor;

        foreach (var item in paged.Items)
        {
            var itemDto = new AiConversationSummaryGrpcDto
            {
                Id = item.Id.ToString("D"),
                ContextMode = (int)item.ContextMode,
                TotalTokensUsed = item.TotalTokensUsed,
                LastActivityAtUtc = ToUtcTimestamp(item.LastActivityAtUtc),
                CreatedAtUtc = ToUtcTimestamp(item.CreatedAtUtc)
            };

            if (item.Title is not null)
                itemDto.Title = item.Title;

            response.Items.Add(itemDto);
        }

        return response;
    }

    public override async Task<GetAiConversationMessagesGrpcResponse> GetAiConversationMessages(
        GetAiConversationMessagesGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();

        var query = new GetAiConversationMessagesQuery(
            UserId: userId,
            ConversationId: ParseGuid(request.ConversationId),
            Cursor: request.HasCursor ? request.Cursor : null,
            PageSize: request.HasPageSize ? request.PageSize : 20);

        var result = await sender.Send(query, context.CancellationToken);
        var paged = result.GetValueOrThrowRpc();

        var response = new GetAiConversationMessagesGrpcResponse
        {
            HasMore = paged.HasMore
        };

        if (paged.NextCursor is not null)
            response.NextCursor = paged.NextCursor;

        foreach (var item in paged.Items)
        {
            var msgDto = new AiMessageGrpcDto
            {
                Id = item.Id.ToString("D"),
                ConversationId = item.ConversationId.ToString("D"),
                SentByUser = item.SentByUser,
                Content = item.Content,
                TokensUsed = item.TokensUsed,
                CreatedAtUtc = ToUtcTimestamp(item.CreatedAtUtc)
            };

            foreach (var ekipId in item.SuggestedEkipIds)
                msgDto.SuggestedEkipIds.Add(ekipId.ToString("D"));

            response.Items.Add(msgDto);
        }

        return response;
    }

    public override async Task<GetAiQuotaStatusGrpcResponse> GetAiQuotaStatus(
        GetAiQuotaStatusGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();

        var query = new GetAiQuotaStatusQuery(userId);
        var result = await sender.Send(query, context.CancellationToken);
        var status = result.GetValueOrThrowRpc();

        return new GetAiQuotaStatusGrpcResponse
        {
            UsedToday = status.UsedToday,
            DailyLimit = status.DailyLimit,
            RemainingToday = status.RemainingToday,
            ResetAtUtc = ToUtcTimestamp(status.ResetAtUtc)
        };
    }

    private static Guid ParseGuid(string? raw) =>
        Guid.TryParse(raw, out var parsed) ? parsed : Guid.Empty;

    private static Timestamp ToUtcTimestamp(DateTime dt) =>
        Timestamp.FromDateTime(DateTime.SpecifyKind(dt, DateTimeKind.Utc));
}