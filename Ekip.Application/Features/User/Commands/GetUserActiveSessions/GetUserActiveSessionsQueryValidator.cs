using Ekip.Application.DTOs.User;
using Ekip.Application.Extensions;
using Ekip.Application.Helpers;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.User.Queries.GetUserActiveSessions;

public sealed class GetUserActiveSessionsQueryValidator : AbstractValidator<GetUserActiveSessionsQuery>
{
    public GetUserActiveSessionsQueryValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 50)
            .WithError(AuthErrors.InvalidPageSize);

        RuleFor(x => x.Cursor)
            .Must(c => CursorCodec.TryDecodeComposite<UserSessionCursor>(c, out _))
            .WithError(AuthErrors.InvalidCursor)
            .When(x => !string.IsNullOrWhiteSpace(x.Cursor));
    }
}