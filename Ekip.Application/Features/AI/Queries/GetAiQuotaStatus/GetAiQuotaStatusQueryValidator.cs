using Ekip.Application.Extensions;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.AI.Queries.GetAiQuotaStatus;

public sealed class GetAiQuotaStatusQueryValidator : AbstractValidator<GetAiQuotaStatusQuery>
{
    public GetAiQuotaStatusQueryValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);
    }
}