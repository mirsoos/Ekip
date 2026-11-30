using Ekip.Api.gRPC;
using Ekip.Api.Grpc.Media;
using Ekip.Application.DTOs.Media;
using Ekip.Application.Features.Media.Commands.CompleteMediaUpload;
using Ekip.Application.Features.Media.Commands.ModerateMediaByAdmin;
using Ekip.Application.Features.Media.Commands.RequestMediaUpload;
using Ekip.Application.Features.Media.Queries.GetMediaAsset;
using Ekip.Application.Features.Media.Queries.GetMediaReadUrl;
using Ekip.Application.Features.Media.Queries.GetMyMediaAssets;
using Ekip.Application.Features.Media.Queries.GetPendingModerationMedia;
using Ekip.Domain.Enums.Media;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace Ekip.Api.gRPC.Services;

public sealed class MediaGrpcService(ISender sender) : MediaGrpc.MediaGrpcBase
{
    [Authorize]
    public override async Task<RequestMediaUploadGrpcResponse> RequestMediaUpload(
        RequestMediaUploadGrpcRequest request,
        ServerCallContext context)
    {
        var command = new RequestMediaUploadCommand(
            UploaderId: context.GetAuthenticatedUserId(),
            UsageContext: (MediaUsageContext)request.UsageContext,
            ContentType: request.ContentType,
            FileSizeBytes: request.FileSizeBytes,
            FileName: request.HasFileName ? request.FileName : null);

        var result = await sender.Send(command, context.CancellationToken);
        var dto = result.GetValueOrThrowRpc();

        var response = new RequestMediaUploadGrpcResponse
        {
            MediaAssetId = dto.MediaAssetId.ToString("D"),
            StorageKey = dto.StorageKey,
            UploadUrl = dto.UploadUrl,
            ExpiresAtUtc = ToUtcTimestamp(dto.ExpiresAtUtc)
        };

        foreach (var (key, value) in dto.RequiredHeaders)
            response.RequiredHeaders[key] = value;

        return response;
    }

    [Authorize]
    public override async Task<MediaAssetGrpcDto> CompleteMediaUpload(
        CompleteMediaUploadGrpcRequest request,
        ServerCallContext context)
    {
        var command = new CompleteMediaUploadCommand(
            IdempotencyKey: ParseGuid(request.IdempotencyKey),
            UploaderId: context.GetAuthenticatedUserId(),
            MediaAssetId: ParseGuid(request.MediaAssetId));

        var result = await sender.Send(command, context.CancellationToken);
        var dto = result.GetValueOrThrowRpc();

        return MapToGrpcDto(dto);
    }

    [Authorize]
    public override async Task<GetMediaAssetsPagedGrpcResponse> GetMyMediaAssets(
        GetMyMediaAssetsGrpcRequest request,
        ServerCallContext context)
    {
        var query = new GetMyMediaAssetsQuery(
            UploaderId: context.GetAuthenticatedUserId(),
            UsageContext: request.HasUsageContext ? (MediaUsageContext)request.UsageContext : null,
            ModerationStatus: request.HasModerationStatus ? (MediaModerationStatus)request.ModerationStatus : null,
            Cursor: request.HasCursor ? request.Cursor : null,
            PageSize: request.HasPageSize ? request.PageSize : 20);

        var result = await sender.Send(query, context.CancellationToken);
        var paged = result.GetValueOrThrowRpc();

        return MapToPagedResponse(paged);
    }

    public override async Task<MediaAssetGrpcDto> GetMediaAsset(
        GetMediaAssetGrpcRequest request,
        ServerCallContext context)
    {
        var query = new GetMediaAssetQuery(
            MediaAssetId: ParseGuid(request.MediaAssetId),
            RequesterId: context.TryGetAuthenticatedUserId(),
            IsAdmin: false);

        var result = await sender.Send(query, context.CancellationToken);
        var dto = result.GetValueOrThrowRpc();

        return MapToGrpcDto(dto);
    }

    public override async Task<MediaReadUrlGrpcResponse> GetMediaReadUrl(
        GetMediaReadUrlGrpcRequest request,
        ServerCallContext context)
    {
        var query = new GetMediaReadUrlQuery(
            MediaAssetId: ParseGuid(request.MediaAssetId),
            RequesterId: context.TryGetAuthenticatedUserId(),
            IsAdmin: false);

        var result = await sender.Send(query, context.CancellationToken);
        var dto = result.GetValueOrThrowRpc();

        return MapToReadUrlResponse(dto);
    }

    [Authorize(Policy = AdminAuthConstants.ModeratorOrAbovePolicy)]
    public override async Task<GetMediaAssetsPagedGrpcResponse> GetPendingModerationMedia(
        GetPendingModerationMediaGrpcRequest request,
        ServerCallContext context)
    {
        var query = new GetPendingModerationMediaQuery(
            ModerationStatus: request.HasModerationStatus
                ? (MediaModerationStatus)request.ModerationStatus
                : MediaModerationStatus.EscalatedToAdmin,
            Cursor: request.HasCursor ? request.Cursor : null,
            PageSize: request.HasPageSize ? request.PageSize : 20);

        var result = await sender.Send(query, context.CancellationToken);
        var paged = result.GetValueOrThrowRpc();

        return MapToPagedResponse(paged);
    }

    [Authorize(Policy = AdminAuthConstants.ModeratorOrAbovePolicy)]
    public override async Task<MediaAssetGrpcDto> GetMediaAssetByAdmin(
        GetMediaAssetGrpcRequest request,
        ServerCallContext context)
    {
        var query = new GetMediaAssetQuery(
            MediaAssetId: ParseGuid(request.MediaAssetId),
            RequesterId: context.GetAuthenticatedUserId(),
            IsAdmin: true);

        var result = await sender.Send(query, context.CancellationToken);
        var dto = result.GetValueOrThrowRpc();

        return MapToGrpcDto(dto);
    }

    [Authorize(Policy = AdminAuthConstants.ModeratorOrAbovePolicy)]
    public override async Task<MediaReadUrlGrpcResponse> GetMediaReadUrlByAdmin(
        GetMediaReadUrlGrpcRequest request,
        ServerCallContext context)
    {
        var query = new GetMediaReadUrlQuery(
            MediaAssetId: ParseGuid(request.MediaAssetId),
            RequesterId: context.GetAuthenticatedUserId(),
            IsAdmin: true);

        var result = await sender.Send(query, context.CancellationToken);
        var dto = result.GetValueOrThrowRpc();

        return MapToReadUrlResponse(dto);
    }

    [Authorize(Policy = AdminAuthConstants.ModeratorOrAbovePolicy)]
    public override async Task<MediaActionGrpcResponse> ModerateMediaByAdmin(
        ModerateMediaByAdminGrpcRequest request,
        ServerCallContext context)
    {
        var command = new ModerateMediaByAdminCommand(
            ActorAdminId: context.GetAuthenticatedUserId(),
            ActorIpAddress: context.ResolveClientIpAddress(request.HasIpAddress ? request.IpAddress : null) ?? string.Empty,
            MediaAssetId: ParseGuid(request.MediaAssetId),
            Approve: request.Approve,
            Reason: request.HasReason ? request.Reason : null);

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new MediaActionGrpcResponse { Success = true };
    }

    private static Guid ParseGuid(string? raw) =>
        Guid.TryParse(raw, out var parsed) ? parsed : Guid.Empty;

    private static Timestamp ToUtcTimestamp(DateTime dt) =>
        Timestamp.FromDateTime(DateTime.SpecifyKind(dt, DateTimeKind.Utc));

    private static MediaAssetGrpcDto MapToGrpcDto(MediaAssetDto item)
    {
        var dto = new MediaAssetGrpcDto
        {
            Id = item.Id.ToString("D"),
            UploaderId = item.UploaderId.ToString("D"),
            UsageContext = (int)item.UsageContext,
            StorageKey = item.StorageKey,
            ModerationStatus = (int)item.ModerationStatus,
            CreatedAtUtc = ToUtcTimestamp(item.CreatedAtUtc)
        };

        if (item.NsfwProbability.HasValue)
            dto.NsfwProbability = (double)item.NsfwProbability.Value;

        if (item.Error is not null)
            dto.Error = item.Error;

        if (item.ScannedAtUtc.HasValue)
            dto.ScannedAtUtc = ToUtcTimestamp(item.ScannedAtUtc.Value);

        if (item.UpdatedAtUtc.HasValue)
            dto.UpdatedAtUtc = ToUtcTimestamp(item.UpdatedAtUtc.Value);

        if (item.PublicUrl is not null)
            dto.PublicUrl = item.PublicUrl;

        return dto;
    }

    private static GetMediaAssetsPagedGrpcResponse MapToPagedResponse(
        Application.Contracts.CursorPagedResult<MediaAssetDto> paged)
    {
        var response = new GetMediaAssetsPagedGrpcResponse { HasMore = paged.HasMore };
        if (paged.NextCursor is not null)
            response.NextCursor = paged.NextCursor;

        foreach (var item in paged.Items)
            response.Items.Add(MapToGrpcDto(item));

        return response;
    }

    private static MediaReadUrlGrpcResponse MapToReadUrlResponse(MediaReadUrlDto item)
    {
        var response = new MediaReadUrlGrpcResponse
        {
            MediaAssetId = item.MediaAssetId.ToString("D"),
            ReadUrl = item.ReadUrl,
            IsPublicUrl = item.IsPublicUrl
        };

        if (item.ExpiresAtUtc.HasValue)
            response.ExpiresAtUtc = ToUtcTimestamp(item.ExpiresAtUtc.Value);

        return response;
    }
}