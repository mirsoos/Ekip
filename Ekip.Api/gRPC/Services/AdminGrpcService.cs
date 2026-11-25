using Ekip.Api.Grpc.Admin;
using Ekip.Application.DTOs.Admin;
using Ekip.Application.Features.Admin.Commands.ActivateAdminTwoFactor;
using Ekip.Application.Features.Admin.Commands.AdminLogin;
using Ekip.Application.Features.Admin.Commands.AdminLogout;
using Ekip.Application.Features.Admin.Commands.AdminRefreshToken;
using Ekip.Application.Features.Admin.Commands.ChangeUserAccountStatus;
using Ekip.Application.Features.Admin.Commands.CreateAdminAccount;
using Ekip.Application.Features.Admin.Commands.DeactivateAdminAccount;
using Ekip.Application.Features.Admin.Commands.RevokeAllAdminSessions;
using Ekip.Application.Features.Admin.Commands.SetupAdminTwoFactor;
using Ekip.Application.Features.Admin.Commands.UpdateAdminAccess;
using Ekip.Application.Features.Admin.Queries.GetAdminAuditLogs;
using Ekip.Application.Features.Admin.Queries.GetCurrentAdminProfile;
using Ekip.Domain.Enums.Admin;
using Ekip.Domain.Enums.User;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace Ekip.Api.gRPC.Services;

public sealed class AdminGrpcService(ISender sender) : AdminGrpc.AdminGrpcBase
{
    private const string UnknownIpFallback = "0.0.0.0";

    public override async Task<AdminAuthTokensGrpcResponse> AdminLogin(
        AdminLoginGrpcRequest request,
        ServerCallContext context)
    {
        var ipAddress = context.ResolveClientIpAddress(request.HasIpAddress ? request.IpAddress : null)
            ?? UnknownIpFallback;

        var command = new AdminLoginCommand(
            UserName: request.UserName,
            Password: request.Password,
            IpAddress: ipAddress,
            TotpCode: request.HasTotpCode ? request.TotpCode : null,
            UserAgent: request.HasUserAgent ? request.UserAgent : null);

        var result = await sender.Send(command, context.CancellationToken);
        return MapTokens(result.GetValueOrThrowRpc());
    }

    public override async Task<AdminAuthTokensGrpcResponse> AdminRefreshToken(
        AdminRefreshTokenGrpcRequest request,
        ServerCallContext context)
    {
        var ipAddress = context.ResolveClientIpAddress(request.HasIpAddress ? request.IpAddress : null)
            ?? UnknownIpFallback;

        var command = new AdminRefreshTokenCommand(
            RefreshToken: request.RefreshToken,
            IpAddress: ipAddress);

        var result = await sender.Send(command, context.CancellationToken);
        return MapTokens(result.GetValueOrThrowRpc());
    }

    [Authorize(Policy = AdminAuthConstants.AdminBasicPolicy)]
    public override async Task<AdminOperationGrpcResponse> AdminLogout(
        AdminLogoutGrpcRequest request,
        ServerCallContext context)
    {
        var adminId = context.GetAuthenticatedUserId();
        var sessionId = context.GetAuthenticatedSessionId();

        var result = await sender.Send(new AdminLogoutCommand(adminId, sessionId), context.CancellationToken);
        result.EnsureSuccess();

        return new AdminOperationGrpcResponse { Success = true };
    }

    [Authorize(Policy = AdminAuthConstants.AdminBasicPolicy)]
    public override async Task<SetupAdminTwoFactorGrpcResponse> SetupAdminTwoFactor(
        SetupAdminTwoFactorGrpcRequest request,
        ServerCallContext context)
    {
        var adminId = context.GetAuthenticatedUserId();

        var result = await sender.Send(new SetupAdminTwoFactorCommand(adminId), context.CancellationToken);
        var dto = result.GetValueOrThrowRpc();

        return new SetupAdminTwoFactorGrpcResponse
        {
            TotpSecret = dto.TotpSecret,
            OtpAuthUri = dto.OtpAuthUri
        };
    }

    [Authorize(Policy = AdminAuthConstants.AdminBasicPolicy)]
    public override async Task<AdminOperationGrpcResponse> ActivateAdminTwoFactor(
        ActivateAdminTwoFactorGrpcRequest request,
        ServerCallContext context)
    {
        var adminId = context.GetAuthenticatedUserId();

        var result = await sender.Send(
            new ActivateAdminTwoFactorCommand(adminId, request.TotpCode),
            context.CancellationToken);

        result.EnsureSuccess();
        return new AdminOperationGrpcResponse { Success = true };
    }

    [Authorize(Policy = AdminAuthConstants.AdminBasicPolicy)]
    public override async Task<AdminAccountGrpcDto> GetCurrentAdminProfile(
        GetCurrentAdminProfileGrpcRequest request,
        ServerCallContext context)
    {
        var adminId = context.GetAuthenticatedUserId();

        var result = await sender.Send(new GetCurrentAdminProfileQuery(adminId), context.CancellationToken);
        var dto = result.GetValueOrThrowRpc();

        var response = new AdminAccountGrpcDto
        {
            AdminId = dto.AdminId.ToString("D"),
            UserName = dto.UserName,
            Email = dto.Email,
            FirstName = dto.FirstName,
            LastName = dto.LastName,
            Role = (int)dto.Role,
            IsTwoFactorActivated = dto.IsTwoFactorActivated,
            IsActive = dto.IsActive,
            CreatedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(dto.CreatedAtUtc, DateTimeKind.Utc))
        };

        if (dto.LastLoginAtUtc.HasValue)
            response.LastLoginAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(dto.LastLoginAtUtc.Value, DateTimeKind.Utc));

        response.AllowedIps.AddRange(dto.AllowedIps);
        response.Permissions.AddRange(dto.Permissions);

        return response;
    }

    [Authorize(Policy = AdminAuthConstants.ModeratorOrAbovePolicy)]
    public override async Task<AdminOperationGrpcResponse> ChangeUserAccountStatus(
        ChangeUserAccountStatusGrpcRequest request,
        ServerCallContext context)
    {
        var actorAdminId = context.GetAuthenticatedUserId();
        var actorIp = context.ResolveClientIpAddress(request.HasIpAddress ? request.IpAddress : null)
            ?? UnknownIpFallback;
        var targetUserId = Guid.TryParse(request.TargetUserId, out var parsed) ? parsed : Guid.Empty;

        var command = new ChangeUserAccountStatusCommand(
            ActorAdminId: actorAdminId,
            ActorIpAddress: actorIp,
            TargetUserId: targetUserId,
            NewStatus: (UserAccountStatus)request.NewStatus,
            Reason: request.HasReason ? request.Reason : null);

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new AdminOperationGrpcResponse { Success = true };
    }

    [Authorize(Policy = AdminAuthConstants.AdminMfaPolicy)]
    public override async Task<GetAdminAuditLogsGrpcResponse> GetAdminAuditLogs(
        GetAdminAuditLogsGrpcRequest request,
        ServerCallContext context)
    {
        Guid? filterAdminId = null;
        if (request.HasAdminId && !string.IsNullOrWhiteSpace(request.AdminId))
            filterAdminId = Guid.TryParse(request.AdminId, out var parsed) ? parsed : Guid.Empty;

        var query = new GetAdminAuditLogsQuery(
            AdminId: filterAdminId,
            ActionType: request.HasActionType ? (AdminActionType)request.ActionType : null,
            TargetEntity: request.HasTargetEntity ? request.TargetEntity : null,
            Cursor: request.HasCursor ? request.Cursor : null,
            PageSize: request.PageSize);

        var result = await sender.Send(query, context.CancellationToken);
        var page = result.GetValueOrThrowRpc();

        var response = new GetAdminAuditLogsGrpcResponse { HasMore = page.HasMore };
        if (page.NextCursor is not null)
            response.NextCursor = page.NextCursor;

        foreach (var item in page.Items)
        {
            var dto = new AdminAuditLogItemGrpcDto
            {
                Id = item.Id.ToString("D"),
                AdminId = item.AdminId.ToString("D"),
                AdminUserName = item.AdminUserName,
                ActionType = (int)item.ActionType,
                TargetEntity = item.TargetEntity,
                TargetId = item.TargetId.ToString("D"),
                NewValueJson = item.NewValueJson,
                AdminIpAddress = item.AdminIpAddress,
                CreatedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.CreatedAtUtc, DateTimeKind.Utc))
            };

            if (item.OldValueJson is not null)
                dto.OldValueJson = item.OldValueJson;

            if (item.Reason is not null)
                dto.Reason = item.Reason;

            response.Items.Add(dto);
        }

        return response;
    }

    [Authorize(Policy = AdminAuthConstants.SuperAdminMfaPolicy)]
    public override async Task<CreateAdminAccountGrpcResponse> CreateAdminAccount(
        CreateAdminAccountGrpcRequest request,
        ServerCallContext context)
    {
        var actorAdminId = context.GetAuthenticatedUserId();
        var actorIp = context.ResolveClientIpAddress(request.HasIpAddress ? request.IpAddress : null)
            ?? UnknownIpFallback;

        var command = new CreateAdminAccountCommand(
            ActorAdminId: actorAdminId,
            ActorIpAddress: actorIp,
            UserName: request.UserName,
            Email: request.Email,
            FirstName: request.FirstName,
            LastName: request.LastName,
            Password: request.Password,
            Role: (AdminRole)request.Role,
            AllowedIps: request.AllowedIps.ToList().AsReadOnly(),
            Permissions: request.Permissions.ToList().AsReadOnly());

        var result = await sender.Send(command, context.CancellationToken);
        var newAdminId = result.GetValueOrThrowRpc();

        return new CreateAdminAccountGrpcResponse { AdminId = newAdminId.ToString("D") };
    }

    [Authorize(Policy = AdminAuthConstants.SuperAdminMfaPolicy)]
    public override async Task<AdminOperationGrpcResponse> UpdateAdminAccess(
        UpdateAdminAccessGrpcRequest request,
        ServerCallContext context)
    {
        var actorAdminId = context.GetAuthenticatedUserId();
        var actorIp = context.ResolveClientIpAddress(request.HasIpAddress ? request.IpAddress : null)
            ?? UnknownIpFallback;
        var targetAdminId = Guid.TryParse(request.TargetAdminId, out var parsed) ? parsed : Guid.Empty;

        var command = new UpdateAdminAccessCommand(
            ActorAdminId: actorAdminId,
            ActorIpAddress: actorIp,
            TargetAdminId: targetAdminId,
            Role: (AdminRole)request.Role,
            AllowedIps: request.AllowedIps.ToList().AsReadOnly(),
            Permissions: request.Permissions.ToList().AsReadOnly(),
            IsActive: request.IsActive,
            Reason: request.HasReason ? request.Reason : null);

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new AdminOperationGrpcResponse { Success = true };
    }

    [Authorize(Policy = AdminAuthConstants.SuperAdminMfaPolicy)]
    public override async Task<AdminOperationGrpcResponse> DeactivateAdminAccount(
        DeactivateAdminAccountGrpcRequest request,
        ServerCallContext context)
    {
        var actorAdminId = context.GetAuthenticatedUserId();
        var actorIp = context.ResolveClientIpAddress(request.HasIpAddress ? request.IpAddress : null)
            ?? UnknownIpFallback;
        var targetAdminId = Guid.TryParse(request.TargetAdminId, out var parsed) ? parsed : Guid.Empty;

        var command = new DeactivateAdminAccountCommand(
            ActorAdminId: actorAdminId,
            ActorIpAddress: actorIp,
            TargetAdminId: targetAdminId,
            Reason: request.HasReason ? request.Reason : null);

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new AdminOperationGrpcResponse { Success = true };
    }

    [Authorize(Policy = AdminAuthConstants.SuperAdminMfaPolicy)]
    public override async Task<RevokeAllAdminSessionsGrpcResponse> RevokeAllAdminSessions(
        RevokeAllAdminSessionsGrpcRequest request,
        ServerCallContext context)
    {
        var actorAdminId = context.GetAuthenticatedUserId();
        var actorIp = context.ResolveClientIpAddress(request.HasIpAddress ? request.IpAddress : null)
            ?? UnknownIpFallback;
        var targetAdminId = Guid.TryParse(request.TargetAdminId, out var parsed) ? parsed : Guid.Empty;

        var command = new RevokeAllAdminSessionsCommand(
            ActorAdminId: actorAdminId,
            TargetAdminId: targetAdminId,
            ActorIpAddress: actorIp,
            Reason: request.HasReason ? request.Reason : null);

        var result = await sender.Send(command, context.CancellationToken);
        var count = result.GetValueOrThrowRpc();

        return new RevokeAllAdminSessionsGrpcResponse { RevokedCount = count };
    }

    private static AdminAuthTokensGrpcResponse MapTokens(AdminAuthTokensDto dto) => new()
    {
        AdminId = dto.AdminId.ToString("D"),
        SessionId = dto.SessionId.ToString("D"),
        Role = (int)dto.Role,
        AccessToken = dto.AccessToken,
        AccessTokenExpiresAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(dto.AccessTokenExpiresAtUtc, DateTimeKind.Utc)),
        RefreshToken = dto.RefreshToken,
        RefreshTokenExpiresAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(dto.RefreshTokenExpiresAtUtc, DateTimeKind.Utc)),
        TokenVersion = dto.TokenVersion,
        RequiresTwoFactorSetup = dto.RequiresTwoFactorSetup
    };
}