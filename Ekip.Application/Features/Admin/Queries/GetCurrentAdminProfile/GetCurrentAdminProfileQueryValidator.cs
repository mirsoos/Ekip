using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Admin;
using FluentValidation;

namespace Ekip.Application.Features.Admin.Queries.GetCurrentAdminProfile;

public sealed class GetCurrentAdminProfileQueryValidator : AbstractValidator<GetCurrentAdminProfileQuery>
{
    public GetCurrentAdminProfileQueryValidator()
    {
        RuleFor(x => x.AdminId)
            .NotEmpty()
            .WithError(AdminErrors.InvalidAdminId);
    }
}