using Ekip.Api.gRPC;
using Ekip.Api.Grpc.Moderation;
using Ekip.Application.Features.Moderation.Commands.ResolveAbuseReport;
using Ekip.Application.Features.Moderation.Commands.SubmitAbuseReport;
using Ekip.Domain.Enums.Moderation;
using Grpc.Core;
using MediatR;

namespace Ekip.Api.gRPC.Services;

public sealed class ModerationGrpcService(ISender sender) : ModerationGrpc.ModerationGrpcBase
{
    public override async Task<SubmitAbuseReportGrpcResponse> SubmitAbuseReport(
        SubmitAbuseReportGrpcRequest request,
        ServerCallContext context)
    {
        var command = new SubmitAbuseReportCommand(
            IdempotencyKey: ParseGuid(request.IdempotencyKey),
            ReporterId: ParseGuid(request.ReporterId),
            TargetId: ParseGuid(request.TargetId),
            TargetType: (ReportTargetType)request.TargetType,
            Reason: (ReportReasonCategory)request.Reason,
            Description: request.HasDescription ? request.Description : null,
            EvidenceMediaAssetIds: ParseGuidList(request.EvidenceMediaAssetIds));

        var result = await sender.Send(command, context.CancellationToken);
        var reportId = result.GetValueOrThrowRpc();

        return new SubmitAbuseReportGrpcResponse
        {
            ReportId = reportId.ToString("D")
        };
    }

    public override async Task<ModerationActionGrpcResponse> ResolveAbuseReport(
        ResolveAbuseReportGrpcRequest request,
        ServerCallContext context)
    {
        var command = new ResolveAbuseReportCommand(
            ReportId: ParseGuid(request.ReportId),
            AdminId: ParseGuid(request.AdminId),
            PenalizeTarget: request.PenalizeTarget,
            AdminNote: request.AdminNote);

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new ModerationActionGrpcResponse { Success = true };
    }

    private static Guid ParseGuid(string? raw) =>
        Guid.TryParse(raw, out var parsed) ? parsed : Guid.Empty;

    private static IReadOnlyCollection<Guid>? ParseGuidList(IReadOnlyCollection<string> rawIds) =>
        rawIds.Count == 0
            ? null
            : rawIds.Select(ParseGuid).ToList();
}