using Ekip.Api.Grpc.Configuration;
using Ekip.Application.DTOs.Configuration;
using Ekip.Application.Features.Configuration.Commands.DeleteSystemSetting;
using Ekip.Application.Features.Configuration.Commands.UpsertSystemSetting;
using Ekip.Application.Features.Configuration.Queries.GetAllSettings;
using Ekip.Application.Features.Configuration.Queries.GetPublicSettingByKey;
using Ekip.Application.Features.Configuration.Queries.GetPublicSettings;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace Ekip.Api.gRPC.Services;

public sealed class ConfigurationGrpcService(ISender sender) : ConfigurationGrpc.ConfigurationGrpcBase
{
    private const string UnknownIpFallback = "0.0.0.0";

    public override async Task<GetPublicSettingsGrpcResponse> GetPublicSettings(
        GetPublicSettingsGrpcRequest request,
        ServerCallContext context)
    {
        var result = await sender.Send(new GetPublicSettingsQuery(), context.CancellationToken);
        var items = result.GetValueOrThrowRpc();

        var response = new GetPublicSettingsGrpcResponse();
        foreach (var item in items)
            response.Items.Add(MapPublicSetting(item));

        return response;
    }

    public override async Task<PublicSettingGrpcDto> GetPublicSettingByKey(
        GetPublicSettingByKeyGrpcRequest request,
        ServerCallContext context)
    {
        var result = await sender.Send(
            new GetPublicSettingByKeyQuery(request.Key),
            context.CancellationToken);

        return MapPublicSetting(result.GetValueOrThrowRpc());
    }

    [Authorize(Policy = AdminAuthConstants.AdminOnlyPolicy)]
    public override async Task<GetAllSettingsGrpcResponse> GetAllSettings(
        GetAllSettingsGrpcRequest request,
        ServerCallContext context)
    {
        var query = new GetAllSettingsQuery(
            KeyPrefix: request.HasKeyPrefix ? request.KeyPrefix : null,
            IsPublic: request.HasIsPublic ? request.IsPublic : null,
            Cursor: request.HasCursor ? request.Cursor : null,
            PageSize: request.PageSize);

        var result = await sender.Send(query, context.CancellationToken);
        var page = result.GetValueOrThrowRpc();

        var response = new GetAllSettingsGrpcResponse { HasMore = page.HasMore };
        if (page.NextCursor is not null)
            response.NextCursor = page.NextCursor;

        foreach (var item in page.Items)
        {
            var dto = new SystemSettingGrpcDto
            {
                Id = item.Id.ToString("D"),
                Key = item.Key,
                ValueJson = item.ValueJson,
                Description = item.Description,
                IsPublic = item.IsPublic,
                CreatedByAdminId = item.CreatedByAdminId.ToString("D"),
                CreatedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.CreatedAtUtc, DateTimeKind.Utc))
            };

            if (item.UpdatedByAdminId.HasValue)
                dto.UpdatedByAdminId = item.UpdatedByAdminId.Value.ToString("D");

            if (item.UpdatedAtUtc.HasValue)
                dto.UpdatedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.UpdatedAtUtc.Value, DateTimeKind.Utc));

            response.Items.Add(dto);
        }

        return response;
    }

    [Authorize(Policy = AdminAuthConstants.SuperAdminOnlyPolicy)]
    public override async Task<UpsertSystemSettingGrpcResponse> UpsertSystemSetting(
        UpsertSystemSettingGrpcRequest request,
        ServerCallContext context)
    {
        var adminId = context.GetAuthenticatedUserId();
        var ipAddress = context.ResolveClientIpAddress(request.HasIpAddress ? request.IpAddress : null)
            ?? UnknownIpFallback;

        var command = new UpsertSystemSettingCommand(
            AdminId: adminId,
            AdminIpAddress: ipAddress,
            Key: request.Key,
            ValueJson: request.ValueJson,
            Description: request.Description,
            IsPublic: request.IsPublic);

        var result = await sender.Send(command, context.CancellationToken);
        var settingId = result.GetValueOrThrowRpc();

        return new UpsertSystemSettingGrpcResponse { SettingId = settingId.ToString("D") };
    }

    [Authorize(Policy = AdminAuthConstants.SuperAdminOnlyPolicy)]
    public override async Task<ConfigurationOperationGrpcResponse> DeleteSystemSetting(
        DeleteSystemSettingGrpcRequest request,
        ServerCallContext context)
    {
        var adminId = context.GetAuthenticatedUserId();
        var ipAddress = context.ResolveClientIpAddress(request.HasIpAddress ? request.IpAddress : null)
            ?? UnknownIpFallback;

        var command = new DeleteSystemSettingCommand(
            AdminId: adminId,
            AdminIpAddress: ipAddress,
            Key: request.Key,
            Reason: request.HasReason ? request.Reason : null);

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new ConfigurationOperationGrpcResponse { Success = true };
    }

    private static PublicSettingGrpcDto MapPublicSetting(PublicSettingDto dto)
    {
        var grpc = new PublicSettingGrpcDto
        {
            Key = dto.Key,
            ValueJson = dto.ValueJson,
            CreatedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(dto.CreatedAtUtc, DateTimeKind.Utc))
        };

        if (dto.UpdatedAtUtc.HasValue)
            grpc.UpdatedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(dto.UpdatedAtUtc.Value, DateTimeKind.Utc));

        return grpc;
    }
}