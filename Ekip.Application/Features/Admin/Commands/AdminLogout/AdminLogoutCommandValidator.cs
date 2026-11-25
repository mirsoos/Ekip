using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Admin;
using FluentValidation;

namespace Ekip.Application.Features.Admin.Commands.AdminLogout;

public sealed class AdminLogoutCommandValidator : AbstractValidator<AdminLogoutCommand>
{
    public AdminLogoutCommandValidator()
    {
        RuleFor(x => x.AdminId)
            .NotEmpty()
            .WithError(AdminErrors.InvalidAdminId);

        RuleFor(x => x.SessionId)
            .NotEmpty()
            .WithError(AdminErrors.InvalidSessionId);
    }
}