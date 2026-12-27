using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Commands.SubmitFaceVerification;

public sealed class SubmitFaceVerificationCommandValidator : AbstractValidator<SubmitFaceVerificationCommand>
{
    public SubmitFaceVerificationCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.SelfieMediaAssetId)
            .NotEmpty()
            .WithError(UserErrors.InvalidSelfieMediaAsset);
    }
}