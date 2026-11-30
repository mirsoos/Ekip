using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Media;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Media.Commands.CompleteMediaUpload;

public sealed class CompleteMediaUploadCommandValidator : AbstractValidator<CompleteMediaUploadCommand>
{
    public CompleteMediaUploadCommandValidator()
    {
        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithError(MediaErrors.InvalidIdempotencyKey);

        RuleFor(x => x.UploaderId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.MediaAssetId)
            .NotEmpty()
            .WithError(MediaErrors.InvalidMediaAssetId);
    }
}