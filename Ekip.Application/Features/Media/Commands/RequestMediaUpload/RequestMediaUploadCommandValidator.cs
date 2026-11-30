using Ekip.Application.Extensions;
using Ekip.Domain.Errors.Media;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Media.Commands.RequestMediaUpload;

public sealed class RequestMediaUploadCommandValidator : AbstractValidator<RequestMediaUploadCommand>
{
    public RequestMediaUploadCommandValidator()
    {
        RuleFor(x => x.UploaderId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.UsageContext)
            .IsInEnum()
            .WithError(MediaErrors.InvalidUsageContext);

        RuleFor(x => x.ContentType)
            .NotEmpty()
            .MaximumLength(100)
            .WithError(MediaErrors.InvalidContentType);

        RuleFor(x => x.FileSizeBytes)
            .GreaterThan(0)
            .WithError(MediaErrors.InvalidFileSize);

        RuleFor(x => x.FileName)
            .MaximumLength(200)
            .WithError(MediaErrors.InvalidFileName)
            .When(x => !string.IsNullOrWhiteSpace(x.FileName));
    }
}