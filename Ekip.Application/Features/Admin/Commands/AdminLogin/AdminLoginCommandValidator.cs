using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Admin;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Admin.Commands.AdminLogin;

public sealed class AdminLoginCommandValidator : AbstractValidator<AdminLoginCommand>
{
    public AdminLoginCommandValidator()
    {
        RuleFor(x => x.UserName)
            .NotEmpty()
            .MaximumLength(50)
            .WithError(AdminErrors.InvalidUsername);

        RuleFor(x => x.Password)
            .NotEmpty()
            .MaximumLength(128)
            .WithError(UserErrors.InvalidPassword);

        RuleFor(x => x.IpAddress)
            .NotEmpty()
            .MaximumLength(64)
            .WithError(AdminErrors.InvalidIpAddress);

        RuleFor(x => x.UserAgent)
            .MaximumLength(500)
            .WithError(AdminErrors.InvalidUserAgent)
            .When(x => !string.IsNullOrWhiteSpace(x.UserAgent));
    }
}