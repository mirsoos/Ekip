using Ekip.Application.Extensions;
using Ekip.Application.Helpers;
using Ekip.Domain.Errors.Billing;
using Ekip.Domain.Errors.User;
using FluentValidation;

namespace Ekip.Application.Features.Billing.Queries.GetWalletLedger;

public sealed class GetWalletLedgerQueryValidator : AbstractValidator<GetWalletLedgerQuery>
{
    public GetWalletLedgerQueryValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithError(UserErrors.InvalidUserId);

        RuleFor(x => x.WalletId)
            .NotEmpty()
            .WithError(BillingErrors.InvalidWalletId);

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 50)
            .WithError(BillingErrors.InvalidPageSize);

        RuleFor(x => x.Cursor)
            .Must(c => CursorCodec.TryDecodeId(c, out _))
            .WithError(BillingErrors.InvalidCursor)
            .When(x => !string.IsNullOrWhiteSpace(x.Cursor));
    }
}