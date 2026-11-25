using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Admin;
using Ekip.Domain.Errors.Configuration;
using Ekip.Domain.Extensions;
using FluentValidation;

namespace Ekip.Application.Features.Configuration.Commands.DeleteSystemSetting;

public sealed class DeleteSystemSettingCommandValidator : AbstractValidator<DeleteSystemSettingCommand>
{
    public DeleteSystemSettingCommandValidator()
    {
        RuleFor(x => x.AdminId)
            .NotEmpty()
            .WithError(AdminErrors.InvalidAdminId);

        RuleFor(x => x.AdminIpAddress)
            .NotEmpty()
            .MaximumLength(64)
            .WithError(AdminErrors.InvalidIpAddress);

        RuleFor(x => x.Key)
            .Must(k => k.TryNormalizeSettingKey(out _))
            .WithError(ConfigurationErrors.InvalidKey);

        RuleFor(x => x.Reason)
            .MaximumLength(1000)
            .WithError(AdminErrors.InvalidReason)
            .When(x => !string.IsNullOrWhiteSpace(x.Reason));
    }
}