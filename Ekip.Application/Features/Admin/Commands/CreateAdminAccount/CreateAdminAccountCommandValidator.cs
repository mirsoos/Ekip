using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Admin;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Admin.Commands.CreateAdminAccount;

public sealed class CreateAdminAccountCommandValidator : AbstractValidator<CreateAdminAccountCommand>
{
    public CreateAdminAccountCommandValidator()
    {
        RuleFor(x => x.ActorAdminId)
            .NotEmpty()
            .WithError(AdminErrors.InvalidAdminId);

        RuleFor(x => x.ActorIpAddress)
            .NotEmpty()
            .MaximumLength(64)
            .WithError(AdminErrors.InvalidIpAddress);

        RuleFor(x => x.UserName)
            .NotEmpty()
            .MinimumLength(3)
            .MaximumLength(50)
            .WithError(AdminErrors.InvalidUsername);

        RuleFor(x => x.Email)
            .NotEmpty()
            .MaximumLength(256)
            .WithError(AdminErrors.InvalidEmail);

        RuleFor(x => x.FirstName)
            .NotEmpty()
            .MaximumLength(100)
            .WithError(AdminErrors.InvalidFirstName);

        RuleFor(x => x.LastName)
            .NotEmpty()
            .MaximumLength(100)
            .WithError(AdminErrors.InvalidLastName);

        RuleFor(x => x.Password)
            .NotEmpty()
            .MinimumLength(10)
            .MaximumLength(128)
            .WithError(UserErrors.InvalidPassword);

        RuleFor(x => x.Role)
            .IsInEnum()
            .WithError(AdminErrors.InvalidRole);
    }
}