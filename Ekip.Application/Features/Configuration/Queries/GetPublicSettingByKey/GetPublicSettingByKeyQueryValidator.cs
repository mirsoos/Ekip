using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Configuration;
using Ekip.Domain.Extensions;
using FluentValidation;

namespace Ekip.Application.Features.Configuration.Queries.GetPublicSettingByKey;

public sealed class GetPublicSettingByKeyQueryValidator : AbstractValidator<GetPublicSettingByKeyQuery>
{
    public GetPublicSettingByKeyQueryValidator()
    {
        RuleFor(x => x.Key)
            .Must(k => k.TryNormalizeSettingKey(out _))
            .WithError(ConfigurationErrors.InvalidKey);
    }
}