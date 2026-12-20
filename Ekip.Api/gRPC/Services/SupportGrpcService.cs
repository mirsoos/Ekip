using Ekip.Api.gRPC;
using Ekip.Api.Grpc.Support;
using Ekip.Application.DTOs.Support;
using Ekip.Application.Features.Support.Commands.CloseTicket;
using Ekip.Application.Features.Support.Commands.CreateTicket;
using Ekip.Application.Features.Support.Commands.ReplyToTicketByAdmin;
using Ekip.Application.Features.Support.Commands.ReplyToTicketByUser;
using Ekip.Application.Features.Support.Queries.GetTicketDetails;
using Ekip.Application.Features.Support.Queries.GetUserTickets;
using Ekip.Domain.Enums.Support;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace Ekip.Api.gRPC.Services;

public sealed class SupportGrpcService(ISender sender) : SupportGrpc.SupportGrpcBase
{
    [Authorize]
    public override async Task<CreateTicketGrpcResponse> CreateTicket(
        CreateTicketGrpcRequest request,
        ServerCallContext context)
    {
        var command = new CreateTicketCommand(
            IdempotencyKey: ParseGuid(request.IdempotencyKey),
            UserId: context.GetAuthenticatedUserId(),
            Subject: request.Subject,
            Category: (TicketCategory)request.Category,
            Priority: (TicketPriority)request.Priority,
            InitialMessageText: request.InitialMessageText,
            AttachmentAssetIds: ParseGuidList(request.AttachmentAssetIds));

        var result = await sender.Send(command, context.CancellationToken);
        var ticketId = result.GetValueOrThrowRpc();

        return new CreateTicketGrpcResponse
        {
            TicketId = ticketId.ToString("D")
        };
    }

    [Authorize]
    public override async Task<ReplyToTicketGrpcResponse> ReplyToTicketByUser(
        ReplyToTicketByUserGrpcRequest request,
        ServerCallContext context)
    {
        var command = new ReplyToTicketByUserCommand(
            TicketId: ParseGuid(request.TicketId),
            UserId: context.GetAuthenticatedUserId(),
            MessageText: request.MessageText,
            AttachmentAssetIds: ParseGuidList(request.AttachmentAssetIds));

        var result = await sender.Send(command, context.CancellationToken);
        var messageId = result.GetValueOrThrowRpc();

        return new ReplyToTicketGrpcResponse
        {
            MessageId = messageId.ToString("D")
        };
    }

    [Authorize(Policy = AdminAuthConstants.SupportOrAbovePolicy)]
    public override async Task<ReplyToTicketGrpcResponse> ReplyToTicketByAdmin(
        ReplyToTicketByAdminGrpcRequest request,
        ServerCallContext context)
    {
        var command = new ReplyToTicketByAdminCommand(
            TicketId: ParseGuid(request.TicketId),
            AdminId: context.GetAuthenticatedUserId(),
            MessageText: request.MessageText,
            AttachmentAssetIds: ParseGuidList(request.AttachmentAssetIds));

        var result = await sender.Send(command, context.CancellationToken);
        var messageId = result.GetValueOrThrowRpc();

        return new ReplyToTicketGrpcResponse
        {
            MessageId = messageId.ToString("D")
        };
    }

    [Authorize]
    public override async Task<SupportActionGrpcResponse> CloseTicket(
            CloseTicketGrpcRequest request,
            ServerCallContext context)
    {
        var command = new CloseTicketCommand(
            TicketId: ParseGuid(request.TicketId),
            ActorId: context.GetAuthenticatedUserId(),
            IsAdmin: false);

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new SupportActionGrpcResponse { Success = true };
    }

    [Authorize(Policy = AdminAuthConstants.SupportOrAbovePolicy)]
    public override async Task<SupportActionGrpcResponse> CloseTicketByAdmin(
        CloseTicketGrpcRequest request,
        ServerCallContext context)
    {
        var command = new CloseTicketCommand(
            TicketId: ParseGuid(request.TicketId),
            ActorId: context.GetAuthenticatedUserId(),
            IsAdmin: true);

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new SupportActionGrpcResponse { Success = true };
    }

    [Authorize]
    public override async Task<GetUserTicketsGrpcResponse> GetUserTickets(
        GetUserTicketsGrpcRequest request,
        ServerCallContext context)
    {
        var query = new GetUserTicketsQuery(
            UserId: context.GetAuthenticatedUserId(),
            Cursor: request.HasCursor ? request.Cursor : null,
            PageSize: request.HasPageSize ? request.PageSize : 20);

        var result = await sender.Send(query, context.CancellationToken);
        var paged = result.GetValueOrThrowRpc();

        var response = new GetUserTicketsGrpcResponse { HasMore = paged.HasMore };
        if (paged.NextCursor is not null)
            response.NextCursor = paged.NextCursor;

        foreach (var item in paged.Items)
            response.Items.Add(MapToSummaryGrpcDto(item));

        return response;
    }

    [Authorize]
    public override async Task<GetTicketDetailsGrpcResponse> GetTicketDetails(
         GetTicketDetailsGrpcRequest request,
         ServerCallContext context)
    {
        var query = new GetTicketDetailsQuery(
            TicketId: ParseGuid(request.TicketId),
            ViewerId: context.GetAuthenticatedUserId(),
            IsAdminViewer: false);

        var result = await sender.Send(query, context.CancellationToken);
        var details = result.GetValueOrThrowRpc();

        return MapToDetailsResponse(details);
    }

    [Authorize(Policy = AdminAuthConstants.SupportOrAbovePolicy)]
    public override async Task<GetTicketDetailsGrpcResponse> GetTicketDetailsByAdmin(
        GetTicketDetailsGrpcRequest request,
        ServerCallContext context)
    {
        var query = new GetTicketDetailsQuery(
            TicketId: ParseGuid(request.TicketId),
            ViewerId: context.GetAuthenticatedUserId(),
            IsAdminViewer: true);

        var result = await sender.Send(query, context.CancellationToken);
        var details = result.GetValueOrThrowRpc();

        return MapToDetailsResponse(details);
    }

    private static Guid ParseGuid(string? raw) =>
        Guid.TryParse(raw, out var parsed) ? parsed : Guid.Empty;

    private static IReadOnlyCollection<Guid>? ParseGuidList(IReadOnlyCollection<string> rawIds) =>
        rawIds.Count == 0
            ? null
            : rawIds.Select(ParseGuid).ToList();

    private static Timestamp ToUtcTimestamp(DateTime dt) =>
        Timestamp.FromDateTime(DateTime.SpecifyKind(dt, DateTimeKind.Utc));

    private static TicketSummaryGrpcDto MapToSummaryGrpcDto(TicketSummaryDto item)
    {
        var dto = new TicketSummaryGrpcDto
        {
            Id = item.Id.ToString("D"),
            UserId = item.UserId.ToString("D"),
            Subject = item.Subject,
            Category = (int)item.Category,
            Priority = (int)item.Priority,
            Status = (int)item.Status,
            CreatedAtUtc = ToUtcTimestamp(item.CreatedAtUtc)
        };

        if (item.AssignedAdminId.HasValue)
            dto.AssignedAdminId = item.AssignedAdminId.Value.ToString("D");

        if (item.UpdatedAtUtc.HasValue)
            dto.UpdatedAtUtc = ToUtcTimestamp(item.UpdatedAtUtc.Value);

        if (item.ClosedAtUtc.HasValue)
            dto.ClosedAtUtc = ToUtcTimestamp(item.ClosedAtUtc.Value);

        return dto;
    }

    private static GetTicketDetailsGrpcResponse MapToDetailsResponse(TicketDetailsDto details)
    {
        var response = new GetTicketDetailsGrpcResponse
        {
            Id = details.Id.ToString("D"),
            UserId = details.UserId.ToString("D"),
            Subject = details.Subject,
            Category = (int)details.Category,
            Priority = (int)details.Priority,
            Status = (int)details.Status,
            CreatedAtUtc = ToUtcTimestamp(details.CreatedAtUtc)
        };

        if (details.AssignedAdminId.HasValue)
            response.AssignedAdminId = details.AssignedAdminId.Value.ToString("D");

        if (details.UpdatedAtUtc.HasValue)
            response.UpdatedAtUtc = ToUtcTimestamp(details.UpdatedAtUtc.Value);

        if (details.ClosedAtUtc.HasValue)
            response.ClosedAtUtc = ToUtcTimestamp(details.ClosedAtUtc.Value);

        foreach (var msg in details.Messages)
            response.Messages.Add(MapToMessageGrpcDto(msg));

        return response;
    }

    private static TicketMessageGrpcDto MapToMessageGrpcDto(TicketMessageDto msg)
    {
        var dto = new TicketMessageGrpcDto
        {
            Id = msg.Id.ToString("D"),
            TicketId = msg.TicketId.ToString("D"),
            SenderId = msg.SenderId.ToString("D"),
            IsFromAdmin = msg.IsFromAdmin,
            MessageText = msg.MessageText,
            CreatedAtUtc = ToUtcTimestamp(msg.CreatedAtUtc)
        };

        foreach (var assetId in msg.AttachmentAssetIds)
            dto.AttachmentAssetIds.Add(assetId.ToString("D"));

        return dto;
    }
}