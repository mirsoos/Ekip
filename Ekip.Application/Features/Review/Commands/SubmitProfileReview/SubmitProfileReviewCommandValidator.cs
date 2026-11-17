using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Review;
using FluentValidation;

namespace Ekip.Application.Features.Review.Commands.SubmitProfileReview;

public sealed class SubmitProfileReviewCommandValidator : AbstractValidator<SubmitProfileReviewCommand>
{
    public SubmitProfileReviewCommandValidator()
    {
        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithError(ReviewErrors.InvalidIdempotencyKey);

        RuleFor(x => x.EkipId)
            .NotEmpty()
            .WithError(ReviewErrors.InvalidEkipId);

        RuleFor(x => x.AuthorUserId)
            .NotEmpty()
            .WithError(ReviewErrors.InvalidAuthorUserId);

        RuleFor(x => x.TargetUserId)
            .NotEmpty()
            .WithError(ReviewErrors.InvalidTargetUserId);

        RuleFor(x => x)
            .Must(x => x.AuthorUserId != x.TargetUserId)
            .WithError(ReviewErrors.SelfReviewNotAllowed);

        RuleFor(x => x.Score)
            .InclusiveBetween(1, 5)
            .WithError(ReviewErrors.InvalidScore);

        RuleFor(x => x.CommentText)
            .MaximumLength(1000)
            .When(x => !string.IsNullOrWhiteSpace(x.CommentText))
            .WithError(ReviewErrors.InvalidComment);
    }
}