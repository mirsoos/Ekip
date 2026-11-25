using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Admin;
using Ekip.Domain.Errors.Configuration;
using Ekip.Domain.Extensions;
using FluentValidation;

namespace Ekip.Application.Features.Configuration.Commands.UpsertSystemSetting;

public sealed class UpsertSystemSettingCommandValidator : AbstractValidator<UpsertSystemSettingCommand>
{
    public UpsertSystemSettingCommandValidator()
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

        RuleFor(x => x.ValueJson)
            .NotEmpty()
            .WithError(ConfigurationErrors.InvalidValueJson);

        RuleFor(x => x.Description)
            .NotEmpty()
            .MaximumLength(500)
            .WithError(ConfigurationErrors.InvalidDescription);
    }
}