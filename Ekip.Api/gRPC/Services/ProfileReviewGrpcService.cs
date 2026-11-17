using Ekip.Api.gRPC;
using Ekip.Api.Grpc.Review;
using Ekip.Application.Features.Review.Commands.SubmitProfileReview;
using Grpc.Core;
using MediatR;

namespace Ekip.Api.gRPC.Services;

public sealed class ProfileReviewGrpcService(ISender sender) : ProfileReviewGrpc.ProfileReviewGrpcBase
{
    public override async Task<SubmitProfileReviewGrpcResponse> SubmitProfileReview(
        SubmitProfileReviewGrpcRequest request,
        ServerCallContext context)
    {
        var idempotencyKey = Guid.TryParse(request.IdempotencyKey, out var parsedKey)
            ? parsedKey
            : Guid.Empty;

        var ekipId = Guid.TryParse(request.EkipId, out var parsedEkipId)
            ? parsedEkipId
            : Guid.Empty;

        var authorUserId = Guid.TryParse(request.AuthorUserId, out var parsedAuthorId)
            ? parsedAuthorId
            : Guid.Empty;

        var targetUserId = Guid.TryParse(request.TargetUserId, out var parsedTargetId)
            ? parsedTargetId
            : Guid.Empty;

        var command = new SubmitProfileReviewCommand(
            IdempotencyKey: idempotencyKey,
            EkipId: ekipId,
            AuthorUserId: authorUserId,
            TargetUserId: targetUserId,
            Score: request.Score,
            CommentText: request.HasCommentText ? request.CommentText : null);

        var result = await sender.Send(command, context.CancellationToken);
        var reviewId = result.GetValueOrThrowRpc();

        return new SubmitProfileReviewGrpcResponse
        {
            ReviewId = reviewId.ToString("D")
        };
    }
}