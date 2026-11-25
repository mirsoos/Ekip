using Ekip.Api.Grpc.EkipApplication;
using Ekip.Application.Features.EkipApplication.Commands.ApplyToEkip;
using Ekip.Application.Features.EkipApplication.Commands.ApproveEkipApplication;
using Ekip.Application.Features.EkipApplication.Commands.RejectEkipApplication;
using Ekip.Domain.Enums.Ekip;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace Ekip.Api.gRPC.Services;

[Authorize]
public sealed class EkipApplicationGrpcService(ISender sender) : EkipApplicationGrpc.EkipApplicationGrpcBase
{
    public override async Task<ApplyToEkipGrpcResponse> ApplyToEkip(
        ApplyToEkipGrpcRequest request,
        ServerCallContext context)
    {
        var applicantId = context.GetAuthenticatedUserId();

        var idempotencyKey = Guid.TryParse(request.IdempotencyKey, out var parsedKey)
            ? parsedKey
            : Guid.Empty;

        var ekipId = Guid.TryParse(request.EkipId, out var parsedEkipId)
            ? parsedEkipId
            : Guid.Empty;

        var companionIds = request.CompanionUserIds
            .Select(x => Guid.TryParse(x, out var g) ? g : Guid.Empty)
            .ToList()
            .AsReadOnly();

        var command = new ApplyToEkipCommand(
            IdempotencyKey: idempotencyKey,
            EkipId: ekipId,
            ApplicantId: applicantId,
            JoinType: (EkipComposition)request.JoinType,
            IntroNote: request.IntroNote,
            CompanionUserIds: companionIds);

        var result = await sender.Send(command, context.CancellationToken);
        var applicationId = result.GetValueOrThrowRpc();

        return new ApplyToEkipGrpcResponse
        {
            ApplicationId = applicationId.ToString("D")
        };
    }

    public override async Task<ApproveEkipApplicationGrpcResponse> ApproveEkipApplication(
        ApproveEkipApplicationGrpcRequest request,
        ServerCallContext context)
    {
        var hostUserId = context.GetAuthenticatedUserId();

        var idempotencyKey = Guid.TryParse(request.IdempotencyKey, out var parsedKey)
            ? parsedKey
            : Guid.Empty;

        var applicationId = Guid.TryParse(request.ApplicationId, out var parsedAppId)
            ? parsedAppId
            : Guid.Empty;

        var command = new ApproveEkipApplicationCommand(
            IdempotencyKey: idempotencyKey,
            ApplicationId: applicationId,
            HostUserId: hostUserId);

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new ApproveEkipApplicationGrpcResponse
        {
            Success = true
        };
    }

    public override async Task<RejectEkipApplicationGrpcResponse> RejectEkipApplication(
        RejectEkipApplicationGrpcRequest request,
        ServerCallContext context)
    {
        var hostUserId = context.GetAuthenticatedUserId();

        var idempotencyKey = Guid.TryParse(request.IdempotencyKey, out var parsedKey)
            ? parsedKey
            : Guid.Empty;

        var applicationId = Guid.TryParse(request.ApplicationId, out var parsedAppId)
            ? parsedAppId
            : Guid.Empty;

        var command = new RejectEkipApplicationCommand(
            IdempotencyKey: idempotencyKey,
            ApplicationId: applicationId,
            HostUserId: hostUserId,
            Reason: request.HasReason ? request.Reason : null);

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new RejectEkipApplicationGrpcResponse
        {
            Success = true
        };
    }
}