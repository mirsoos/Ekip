using Ekip.Api.Grpc.EkipApplication;
using Ekip.Application.Features.EkipApplication.Commands.ApplyToEkip;
using Ekip.Application.Features.EkipApplication.Commands.ApproveEkipApplication;
using Ekip.Application.Features.EkipApplication.Commands.CancelEkipApplication;
using Ekip.Application.Features.EkipApplication.Commands.RejectEkipApplication;
using Ekip.Application.Features.EkipApplication.Queries.GetEkipApplications;
using Ekip.Application.Features.EkipApplication.Queries.GetMyEkipApplications;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Enums.EkipApplication;
using Google.Protobuf.WellKnownTypes;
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
    public override async Task<CancelEkipApplicationGrpcResponse> CancelEkipApplication(
        CancelEkipApplicationGrpcRequest request,
        ServerCallContext context)
    {
        var applicantUserId = context.GetAuthenticatedUserId();
        var applicationId = Guid.TryParse(request.ApplicationId, out var parsedAppId)
            ? parsedAppId
            : Guid.Empty;

        var result = await sender.Send(
            new CancelEkipApplicationCommand(applicationId, applicantUserId),
            context.CancellationToken);

        result.EnsureSuccess();
        return new CancelEkipApplicationGrpcResponse { Success = true };
    }

    public override async Task<GetEkipApplicationsGrpcResponse> GetEkipApplications(
        GetEkipApplicationsGrpcRequest request,
        ServerCallContext context)
    {
        var viewerUserId = context.GetAuthenticatedUserId();
        var ekipId = Guid.TryParse(request.EkipId, out var parsedEkipId)
            ? parsedEkipId
            : Guid.Empty;

        var result = await sender.Send(
            new GetEkipApplicationsQuery(
                EkipId: ekipId,
                ViewerUserId: viewerUserId,
                StatusFilter: request.HasStatusFilter ? (EkipApplicationStatus)request.StatusFilter : null,
                Cursor: request.HasCursor ? request.Cursor : null,
                PageSize: request.HasPageSize ? request.PageSize : 20),
            context.CancellationToken);

        var paged = result.GetValueOrThrowRpc();
        var response = new GetEkipApplicationsGrpcResponse { HasMore = paged.HasMore };
        if (paged.NextCursor is not null)
            response.NextCursor = paged.NextCursor;

        foreach (var item in paged.Items)
        {
            var grpcItem = new EkipApplicationItemGrpcDto
            {
                ApplicationId = item.ApplicationId.ToString("D"),
                EkipId = item.EkipId.ToString("D"),
                ApplicantId = item.ApplicantId.ToString("D"),
                ApplicantUsername = item.ApplicantUsername,
                ApplicantFirstName = item.ApplicantFirstName,
                ApplicantLastName = item.ApplicantLastName,
                ApplicantIsFaceVerified = item.ApplicantIsFaceVerified,
                ApplicantLevel = item.ApplicantLevel,
                ApplicantPublicScore = (double)item.ApplicantPublicScore,
                JoinType = (int)item.JoinType,
                PartySize = item.PartySize,
                IntroNote = item.IntroNote,
                Status = (int)item.Status,
                CreatedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.CreatedAtUtc, DateTimeKind.Utc))
            };

            if (item.ApplicantAvatarAssetId.HasValue)
                grpcItem.ApplicantAvatarAssetId = item.ApplicantAvatarAssetId.Value.ToString("D");

            if (item.UpdatedAtUtc.HasValue)
                grpcItem.UpdatedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.UpdatedAtUtc.Value, DateTimeKind.Utc));

            grpcItem.CompanionUserIds.AddRange(item.CompanionUserIds.Select(id => id.ToString("D")));
            response.Items.Add(grpcItem);
        }

        return response;
    }

    public override async Task<GetMyEkipApplicationsGrpcResponse> GetMyEkipApplications(
        GetMyEkipApplicationsGrpcRequest request,
        ServerCallContext context)
    {
        var applicantUserId = context.GetAuthenticatedUserId();

        var result = await sender.Send(
            new GetMyEkipApplicationsQuery(
                ApplicantUserId: applicantUserId,
                StatusFilter: request.HasStatusFilter ? (EkipApplicationStatus)request.StatusFilter : null,
                Cursor: request.HasCursor ? request.Cursor : null,
                PageSize: request.HasPageSize ? request.PageSize : 20),
            context.CancellationToken);

        var paged = result.GetValueOrThrowRpc();
        var response = new GetMyEkipApplicationsGrpcResponse { HasMore = paged.HasMore };
        if (paged.NextCursor is not null)
            response.NextCursor = paged.NextCursor;

        foreach (var item in paged.Items)
        {
            var grpcItem = new MyEkipApplicationItemGrpcDto
            {
                ApplicationId = item.ApplicationId.ToString("D"),
                EkipId = item.EkipId.ToString("D"),
                EkipTitle = item.EkipTitle,
                EkipLocationName = item.EkipLocationName,
                EkipEventDateTimeUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.EkipEventDateTimeUtc, DateTimeKind.Utc)),
                EkipLifecycleStatus = (int)item.EkipLifecycleStatus,
                JoinType = (int)item.JoinType,
                PartySize = item.PartySize,
                IntroNote = item.IntroNote,
                Status = (int)item.Status,
                CreatedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.CreatedAtUtc, DateTimeKind.Utc))
            };

            if (item.EkipCoverMediaAssetId.HasValue)
                grpcItem.EkipCoverMediaAssetId = item.EkipCoverMediaAssetId.Value.ToString("D");

            if (item.UpdatedAtUtc.HasValue)
                grpcItem.UpdatedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.UpdatedAtUtc.Value, DateTimeKind.Utc));

            grpcItem.CompanionUserIds.AddRange(item.CompanionUserIds.Select(id => id.ToString("D")));
            response.Items.Add(grpcItem);
        }

        return response;
    }
}