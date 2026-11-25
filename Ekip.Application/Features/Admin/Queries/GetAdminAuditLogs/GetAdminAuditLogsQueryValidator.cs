using Ekip.Application.Extensions;
using Ekip.Application.Helpers;
using Ekip.Domain.Errors.Admin;
using FluentValidation;

namespace Ekip.Application.Features.Admin.Queries.GetAdminAuditLogs;

public sealed class GetAdminAuditLogsQueryValidator : AbstractValidator<GetAdminAuditLogsQuery>
{
    public GetAdminAuditLogsQueryValidator()
    {
        RuleFor(x => x.AdminId)
            .Must(id => id is null || id != Guid.Empty)
            .WithError(AdminErrors.InvalidAdminId);

        RuleFor(x => x.ActionType)
            .IsInEnum()
            .WithError(AdminErrors.InvalidActionType)
            .When(x => x.ActionType.HasValue);

        RuleFor(x => x.TargetEntity)
            .MaximumLength(100)
            .WithError(AdminErrors.InvalidTargetEntity)
            .When(x => !string.IsNullOrWhiteSpace(x.TargetEntity));

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 50)
            .WithError(AdminErrors.InvalidPageSize);

        RuleFor(x => x.Cursor)
            .Must(c => CursorCodec.TryDecodeId(c, out _))
            .WithError(AdminErrors.InvalidCursor)
            .When(x => !string.IsNullOrWhiteSpace(x.Cursor));
    }
}