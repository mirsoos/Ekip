using Ekip.Application.Contracts;

namespace Ekip.Application.Features.Review.Commands.SubmitProfileReview;

public sealed record SubmitProfileReviewCommand(
    Guid IdempotencyKey,
    Guid EkipId,
    Guid AuthorUserId,
    Guid TargetUserId,
    int Score,
    string? CommentText = null) : ICommand<Guid>;