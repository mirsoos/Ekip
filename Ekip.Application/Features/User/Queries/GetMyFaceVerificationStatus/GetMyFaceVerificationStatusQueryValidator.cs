using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Queries.GetMyFaceVerificationStatus;

public sealed class GetMyFaceVerificationStatusQueryValidator : AbstractValidator<GetMyFaceVerificationStatusQuery>
{
    public GetMyFaceVerificationStatusQueryValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);
    }
}