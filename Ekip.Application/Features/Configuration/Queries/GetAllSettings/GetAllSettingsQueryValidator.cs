using Ekip.Application.Extensions;
using Ekip.Application.Helpers;
using Ekip.Domain.Errors.Configuration;
using FluentValidation;

namespace Ekip.Application.Features.Configuration.Queries.GetAllSettings;

public sealed class GetAllSettingsQueryValidator : AbstractValidator<GetAllSettingsQuery>
{
    public GetAllSettingsQueryValidator()
    {
        RuleFor(x => x.KeyPrefix)
            .MaximumLength(150)
            .WithError(ConfigurationErrors.InvalidKey)
            .When(x => !string.IsNullOrWhiteSpace(x.KeyPrefix));

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 50)
            .WithError(ConfigurationErrors.InvalidPageSize);

        RuleFor(x => x.Cursor)
            .Must(c => CursorCodec.TryDecodeId(c, out _))
            .WithError(ConfigurationErrors.InvalidCursor)
            .When(x => !string.IsNullOrWhiteSpace(x.Cursor));
    }
}