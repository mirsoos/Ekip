using Ekip.Api.Grpc.EkipApplication;
using Ekip.Application.Features.EkipApplication.Commands.ApplyToEkip;
using Ekip.Domain.Enums.Ekip;
using Grpc.Core;
using MediatR;

namespace Ekip.Api.gRPC.Services;

public sealed class EkipApplicationGrpcService(ISender sender) : EkipApplicationGrpc.EkipApplicationGrpcBase
{
    public override async Task<ApplyToEkipGrpcResponse> ApplyToEkip(
        ApplyToEkipGrpcRequest request,
        ServerCallContext context)
    {
        var idempotencyKey = Guid.TryParse(request.IdempotencyKey, out var parsedKey)
            ? parsedKey
            : Guid.Empty;

        var ekipId = Guid.TryParse(request.EkipId, out var parsedEkipId)
            ? parsedEkipId
            : Guid.Empty;

        var applicantId = Guid.TryParse(request.ApplicantId, out var parsedApplicantId)
            ? parsedApplicantId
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
}